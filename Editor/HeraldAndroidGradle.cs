// Compiled only while the build target is Android, so a Unity install without that build support still compiles.
#if UNITY_ANDROID
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor.Android;
using UnityEditor.Build;

namespace HeraldSDK.Editor
{
    /// <summary>
    /// Adds the herald-android modules from JitPack to the generated Gradle project, so no External Dependency Manager
    /// or custom Gradle template is needed: JitPack goes into settings.gradle, the dependencies into unityLibrary (which
    /// compiles the Java bridge), and keep rules for R8 into unityLibrary's proguard-unity.txt.
    /// </summary>
    public sealed class HeraldAndroidGradle : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            var buildGradle = Path.Combine(unityLibraryPath, "build.gradle");
            File.WriteAllText(buildGradle, AddDependencies(File.ReadAllText(buildGradle)));

            var settingsGradle = Path.Combine(Directory.GetParent(unityLibraryPath).FullName, "settings.gradle");
            File.WriteAllText(settingsGradle, AddJitPack(File.ReadAllText(settingsGradle)));

            var proguard = Path.Combine(unityLibraryPath, "proguard-unity.txt");
            var rules = File.Exists(proguard) ? File.ReadAllText(proguard) : "";
            if (!rules.Contains(KeepRules)) File.WriteAllText(proguard, rules + "\n" + KeepRules + "\n");
        }

        // Keep in step with Tests~/android/build.gradle.kts.
        internal static readonly string Dependencies =
            "    implementation 'com.github.Runherald.herald-android:herald-core:" + Herald.SdkVersion + "'\n" +
            "    implementation 'com.github.Runherald.herald-android:herald-ui:" + Herald.SdkVersion + "'\n" +
            "    implementation 'com.github.Runherald.herald-android:herald-fcm:" + Herald.SdkVersion + "'\n" +
            "    implementation 'org.jetbrains.kotlinx:kotlinx-coroutines-android:1.8.1'\n";

        internal const string JitPack = "maven { url 'https://jitpack.io' }";

        // C# reaches the bridge by name through JNI; the bridge reads herald-core's lifecycle field by name.
        internal const string KeepRules =
            "-keep class com.herald.unity.** { *; }\n" +
            "-keepclassmembers class com.herald.sdk.Herald { *** lifecycle; }";

        /// <summary>Inserts the dependencies at the top of unityLibrary's top-level dependencies block.</summary>
        internal static string AddDependencies(string buildGradle)
        {
            if (buildGradle.Contains("herald-android:herald-core")) return buildGradle;
            var block = Regex.Match(buildGradle, @"^dependencies\s*\{[^\n]*\n", RegexOptions.Multiline);
            if (!block.Success) throw new BuildFailedException("Herald: no top-level dependencies block in unityLibrary/build.gradle");
            return buildGradle.Insert(block.Index + block.Length, Dependencies);
        }

        /// <summary>Adds JitPack after Maven Central in settings.gradle's dependency repositories (where Unity 6 declares them).</summary>
        internal static string AddJitPack(string settingsGradle)
        {
            if (settingsGradle.Contains("jitpack.io")) return settingsGradle;
            var repositories = Regex.Match(settingsGradle, @"dependencyResolutionManagement\s*\{[^}]*?repositories\s*\{[^}]*?mavenCentral\(\)[^\n]*\n");
            if (!repositories.Success)
                throw new BuildFailedException("Herald: no dependencyResolutionManagement repositories with mavenCentral() in settings.gradle (Unity 6 or later is required)");
            return settingsGradle.Insert(repositories.Index + repositories.Length, "        " + JitPack + "\n");
        }
    }
}
#endif
