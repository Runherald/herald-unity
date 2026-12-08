// Compiled only while the build target is iOS, so a Unity install without that build support still compiles.
#if UNITY_IOS
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace HeraldSDK.Editor
{
    /// <summary>
    /// Adds the herald-ios Swift package (HeraldSDK and HeraldUI) to UnityFramework, which compiles the Swift bridge,
    /// and turns on Unity's remote notification forwarding so the bridge receives the APNs token.
    /// </summary>
    public static class HeraldIosPostProcess
    {
        public const string PackageUrl = "https://github.com/Runherald/herald-ios";

        [PostProcessBuild(100)]
        public static void OnPostprocessBuild(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            if (!SupportsHerald(PlayerSettings.iOS.targetOSVersionString))
                throw new BuildFailedException("Herald needs iOS 16 or later: set Player Settings > iOS > Target minimum iOS Version to 16.0.");

            var projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            var framework = project.GetUnityFrameworkTargetGuid();
            var package = project.AddRemotePackageReferenceAtVersion(PackageUrl, Herald.SdkVersion);
            project.AddRemotePackageFrameworkToProject(framework, "HeraldSDK", package, false);
            project.AddRemotePackageFrameworkToProject(framework, "HeraldUI", package, false);
            project.SetBuildProperty(framework, "SWIFT_VERSION", "5.0"); // the bridge's language mode
            project.WriteToFile(projectPath);

            var preprocessor = Path.Combine(path, "Classes", "Preprocessor.h");
            File.WriteAllText(preprocessor, EnableRemoteNotifications(File.ReadAllText(preprocessor)));
        }

        internal static bool SupportsHerald(string targetOSVersion) =>
            Version.TryParse(targetOSVersion.Contains(".") ? targetOSVersion : targetOSVersion + ".0", out var v) && v.Major >= 16;

        /// <summary>Unity compiles out its didRegisterForRemoteNotifications forwarding unless this is 1.</summary>
        internal static string EnableRemoteNotifications(string preprocessorHeader) =>
            preprocessorHeader.Replace("#define UNITY_USES_REMOTE_NOTIFICATIONS 0", "#define UNITY_USES_REMOTE_NOTIFICATIONS 1");
    }
}
#endif
