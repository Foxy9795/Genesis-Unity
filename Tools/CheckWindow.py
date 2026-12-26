"""Verify the real Windows player and embedded HWND geometry."""
import argparse
import ctypes
from ctypes import wintypes as w
import json
import time

user32 = ctypes.WinDLL("user32", use_last_error=True)

def winapi(name, result, *arguments):
    call = getattr(user32, name)
    call.restype = result
    call.argtypes = arguments
    return call

enum_callback = ctypes.WINFUNCTYPE(w.BOOL, w.HWND, w.LPARAM)
enum_windows = winapi("EnumWindows", w.BOOL, enum_callback, w.LPARAM)
get_pid = winapi("GetWindowThreadProcessId", w.DWORD, w.HWND, ctypes.POINTER(w.DWORD))
rect = winapi("GetWindowRect", w.BOOL, w.HWND, ctypes.POINTER(w.RECT))
client_rect = winapi("GetClientRect", w.BOOL, w.HWND, ctypes.POINTER(w.RECT))
client_origin = winapi("ClientToScreen", w.BOOL, w.HWND, ctypes.POINTER(w.POINT))
get_window = winapi("GetWindow", w.HWND, w.HWND, w.UINT)
visible = winapi("IsWindowVisible", w.BOOL, w.HWND)
get_style = winapi("GetWindowLongPtrW", ctypes.c_ssize_t, w.HWND, ctypes.c_int)
is_zoomed = winapi("IsZoomed", w.BOOL, w.HWND)
send = winapi("SendMessageW", w.LPARAM, w.HWND, w.UINT, w.WPARAM, w.LPARAM)
try:
    winapi("SetThreadDpiAwarenessContext", w.HANDLE, w.HANDLE)(w.HANDLE(-4))
except AttributeError:
    pass

def pid(hwnd):
    owner = w.DWORD()
    get_pid(hwnd, ctypes.byref(owner))
    return owner.value

def children(hwnd):
    child = get_window(hwnd, 5)
    while child:
        yield child
        child = get_window(child, 2)

def screen_rect(hwnd):
    result = w.RECT()
    assert rect(hwnd, ctypes.byref(result))
    return result.left, result.top, result.right, result.bottom

def client_bounds(hwnd):
    result, origin = w.RECT(), w.POINT()
    assert client_rect(hwnd, ctypes.byref(result)) and client_origin(hwnd, ctypes.byref(origin))
    return origin.x, origin.y, origin.x + result.right, origin.y + result.bottom

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("pid", type=int)
parser.add_argument("mode", choices=("maximize", "restore", "embedded", "native"))
args = parser.parse_args()
windows = []

@enum_callback
def visit(hwnd, _):
    if pid(hwnd) == args.pid and visible(hwnd):
        windows.append(hwnd)
    return True

enum_windows(visit, 0)
assert windows, f"No game window belongs to PID {args.pid}"
player = max(windows, key=lambda hwnd: client_bounds(hwnd)[2] - client_bounds(hwnd)[0])
if args.mode in ("maximize", "restore"):
    if args.mode == "maximize":
        assert get_style(player, -16) & 0x10000, "Windows maximize button is disabled"
    command = 0xF030 if args.mode == "maximize" else 0xF120
    send(player, 0x0112, command, 0)
    deadline = time.monotonic() + 4
    while time.monotonic() < deadline and bool(is_zoomed(player)) != (args.mode == "maximize"):
        time.sleep(.1)
    assert bool(is_zoomed(player)) == (args.mode == "maximize"), "The window did not switch to the requested state"

bounds = client_bounds(player)
if args.mode == "embedded":
    host = next((child for child in children(player) if visible(child) and pid(child) != args.pid), None)
    assert host is not None, "The campaign host is missing"
    assert screen_rect(host) == bounds, f"Campaign HWND {screen_rect(host)} does not fill Unity {bounds}"
    viewport = [screen_rect(child) for child in children(host) if visible(child)]
    assert bounds in viewport, f"No visible campaign viewport fills the client area: {viewport}"

print(json.dumps({"mode": args.mode, "zoomed": bool(is_zoomed(player)), "unityClient": bounds}))
