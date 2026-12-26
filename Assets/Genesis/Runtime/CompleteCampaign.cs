using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace Genesis
{
    internal sealed class CompleteCampaign : IDisposable
    {
        private Process host;
        private string errorPath;
        private bool? requestedFullscreen;
        private float nextFullscreenCheck;
        public bool Open => host != null && !host.HasExited;

        public string Launch()
        {
            if (Open) return null;
            if (Application.platform != RuntimePlatform.WindowsPlayer)
                return "Complete Campaign is available in the Windows player.";
            var payload = Path.Combine(Application.streamingAssetsPath, "CompleteCampaign");
            var executable = Path.Combine(payload, "GenesisCampaignHost.exe");
            if (!File.Exists(executable))
                return "This build is missing the complete campaign bundle.";

            using var parent = Process.GetCurrentProcess();
            var window = parent.MainWindowHandle;
            if (window == IntPtr.Zero) return "The Unity window is still opening. Try again.";
            errorPath = Path.Combine(Path.GetTempPath(), $"genesis-{Guid.NewGuid():N}.txt");
            requestedFullscreen=null;
            nextFullscreenCheck=0;
            string arguments = $"{window.ToInt64()} \"{errorPath}\" {(Screen.fullScreen ? 1 : 0)}";
            var command = Environment.GetCommandLineArgs();
            int option = Array.IndexOf(command, "-genesis-complete-smoke");
            if (option >= 0 && option + 1 < command.Length && int.TryParse(command[option + 1], out var port))
                arguments += " " + port;
            try
            {
                host = Process.Start(new ProcessStartInfo(executable, arguments) {
                    WorkingDirectory = payload,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
                return host == null ? "Unable to start the complete campaign." : null;
            }
            catch (Exception error)
            {
                return error.GetBaseException().Message;
            }
        }

        public bool TryReadFullscreen(out bool fullscreen)
        {
            fullscreen=false;
            if(errorPath==null||Time.realtimeSinceStartup<nextFullscreenCheck)return false;
            nextFullscreenCheck=Time.realtimeSinceStartup+.10f;
            string path=errorPath+".fullscreen";
            if(!File.Exists(path))return false;
            try
            {
                string command=File.ReadAllText(path);
                if(command!="1"&&command!="0")return false;
                fullscreen=command=="1";
                if(requestedFullscreen==fullscreen)return false;
                requestedFullscreen=fullscreen;
                return true;
            }
            catch(IOException) {return false;}
            catch(UnauthorizedAccessException) {return false;}
        }

        public bool TakeClosed(out string message)
        {
            message = null;
            if (host == null || !host.HasExited) return false;
            if (File.Exists(errorPath)) message = File.ReadAllText(errorPath);
            if (string.IsNullOrEmpty(message) && host.ExitCode != 0)
                message = "The complete campaign closed unexpectedly.";
            Dispose();
            return true;
        }

        public void Dispose()
        {
            if (host != null)
            {
                try { if (!host.HasExited) host.Kill(); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
                finally { host.Dispose(); host = null; }
            }
            if(errorPath!=null)
            {
                try
                {
                    File.Delete(errorPath);
                    File.Delete(errorPath+".fullscreen");
                    File.Delete(errorPath+".fullscreen.tmp");
                }
                catch(IOException) { }
                catch(UnauthorizedAccessException) { }
            }
            errorPath = null;
        }
    }
}
