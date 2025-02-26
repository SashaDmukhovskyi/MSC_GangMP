using MSCLoader;
using UnityEngine;

namespace GangMP  
{
    public class GangMP : Mod
    {
        public override string ID => "GangMP"; // Your (unique) mod ID 
        public override string Name => "GangMP"; // Your mod name
        public override string Author => "QURITT78"; // Name of the Author (your name)
        public override string Version => "1.0"; // Version
        public override string Description => ""; // Short description of your mod

        public override void ModSetup()
        {   
            SetupFunction(Setup.OnLoad, Mod_OnLoad);     
            SetupFunction(Setup.ModSettings, Mod_Settings);
        }

        private void Mod_Settings()
        {
            // All settings should be created here. 
            // DO NOT put anything that isn't settings or keybinds in here!
        }
           
        private void Mod_OnLoad()
        {
            // Called once, when mod is loading after game is fully loaded
        }     
    }
}
