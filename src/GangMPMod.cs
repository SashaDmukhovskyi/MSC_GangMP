using MSCLoader;
using UnityEngine;

namespace GangMP
{
    public sealed class GangMPMod : Mod
    {
        public override string ID { get { return "GangMP"; } }
        public override string Name { get { return ID; } }
        public override string Author { get { return "GangMP"; } }
        public override string Version { get { return "0.0.2-dev"; } }

        public override void ModSetup()
        {
            SetupFunction(Setup.OnMenuLoad, OnMenuLoad);
        }

        private void OnMenuLoad()
        {
            if (Object.FindObjectOfType(typeof(LobbyMenu)) != null) return;
            new GameObject("GangMP.Menu").AddComponent<LobbyMenu>();
            ModConsole.Print("[GangMP] " + Version + " menu loaded.");
        }
    }
}
