using HMUI;
using IPA.Utilities;
using UnityEngine;
using Zenject;

namespace BeatSinger.Helpers
{
    public static class Accessors
    {
        public static readonly FieldAccessor<MonoInstallerBase, DiContainer>.Accessor Access_DiContainer
            = FieldAccessor<MonoInstallerBase, DiContainer>.GetAccessor("<Container>k__BackingField");
    }
}
