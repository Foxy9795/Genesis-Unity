using System;
using System.IO;
using UnityEngine;

namespace Genesis
{
    internal static class CheckpointStore
    {
        public static bool Exists(string file) => File.Exists(file)||File.Exists(file+".bak");

        public static Campaign Load(string file,out bool recovered)
        {
            recovered=false;
            if(!Exists(file))throw new FileNotFoundException("There is no native checkpoint yet.");
            if(TryRead(file,out var campaign))return campaign;
            if(TryRead(file+".bak",out campaign))
            {
                recovered=true;
                return campaign;
            }
            throw new InvalidOperationException("Neither native checkpoint could be loaded. Your save files are still on disk.");
        }

        private static bool TryRead(string file,out Campaign campaign)
        {
            campaign=null;
            if(!File.Exists(file))return false;
            try
            {
                campaign=Campaign.Restore(File.ReadAllText(file));
                return true;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
            {
                return false;
            }
        }

        public static void Save(string file,Campaign campaign,bool preserveBackup=false)
        {
            string staging=file+".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(staging,JsonUtility.ToJson(campaign));
                if(File.Exists(file))File.Replace(staging,file,preserveBackup?null:file+".bak");
                else File.Move(staging,file);
            }
            finally
            {
                try { if(File.Exists(staging))File.Delete(staging); }
                catch(IOException) { }
                catch(UnauthorizedAccessException) { }
            }
        }
    }
}
