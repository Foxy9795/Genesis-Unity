using System;
using UnityEngine;

namespace Genesis
{
    internal sealed class WoodlandModels
    {
        [Serializable] private sealed class Trees
        {
            public ArchitectureModels.Surface broadleaf, fir;
        }
        [Serializable] private sealed class FileData
        {
            public Trees near, far;
        }

        internal readonly Mesh BroadleafNear,BroadleafFar,FirNear,FirFar;

        internal WoodlandModels()
        {
            var asset=Resources.Load<TextAsset>("Genesis/Woodland");
            var data=JsonUtility.FromJson<FileData>(asset.text);
            BroadleafNear=data.near.broadleaf.Create("Detailed broadleaf");
            BroadleafFar=data.far.broadleaf.Create("Distant broadleaf");
            FirNear=data.near.fir.Create("Detailed silver fir");
            FirFar=data.far.fir.Create("Distant silver fir");
        }
    }
}

