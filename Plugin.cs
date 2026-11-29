using System;
using HarmonyLib;
using IPA;
using IPALogger = IPA.Logging.Logger;

namespace PlayStream
{
    [Plugin(RuntimeOptions.SingleStartInit)]
    internal sealed class Plugin
    {
        private Harmony _harmony;

        internal static IPALogger Log { get; private set; }

        [Init]
        public Plugin(IPALogger logger)
        {
            Log = logger;
            _harmony = new Harmony("zorgoz.PlayStream");
            try
            {
                _harmony.PatchAll(typeof(Plugin).Assembly);
                Log.Info("PlayStream initialized.");
            }
            catch (Exception exception)
            {
                Log.Error("PlayStream could not install its Harmony patches: " + exception);
            }
        }

        [OnStart]
        public void OnStart()
        {
            Log.Info("PlayStream started.");
        }

        [OnExit]
        public void OnExit()
        {
            PlayStreamRuntime.Shutdown();
            _harmony?.UnpatchSelf();
            Log.Info("PlayStream stopped.");
        }
    }
}
