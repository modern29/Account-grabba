using BepInEx;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;

namespace AccountGrabber;

[BepInPlugin("hydralum.accountgrabber", "Account Grabber", "1.0.0")]
public sealed class Plugin : BasePlugin
{
    public override void Load()
    {
        ClassInjector.RegisterTypeInIl2Cpp<TouchOverlay>();

        UnityEngine.GameObject host =
            new UnityEngine.GameObject("AccountGrabber");

        UnityEngine.Object.DontDestroyOnLoad(host);
        host.AddComponent<TouchOverlay>();

        Log.LogInfo("Account Grabber loaded.");
    }
}
