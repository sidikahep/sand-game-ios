using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Sandwright.EditorTools
{
    public static class IosPlayerSetup
    {
        [InitializeOnLoadMethod]
        static void ApplyOnLoad()
        {
            Apply();
        }

        public static void Apply()
        {
            PlayerSettings.companyName = "Sandwright";
            PlayerSettings.productName = "Sandwright";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.sandwright.dunes");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetArchitecture(NamedBuildTarget.iOS, 1);
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.SetApiCompatibilityLevel(NamedBuildTarget.iOS, ApiCompatibilityLevel.NET_Standard);
            PlayerSettings.SetMobileMTRendering(NamedBuildTarget.iOS, true);
            PlayerSettings.stripEngineCode = true;
        }
    }
}
