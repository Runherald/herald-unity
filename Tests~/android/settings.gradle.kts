// Compiles Plugins/Android/HeraldUnityBridge.java against the same herald-android artifacts the Unity build adds
// (Editor/HeraldAndroidGradle.cs), and unit-tests it. Run: ../../../android/gradlew -p . testDebugUnitTest
pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}
dependencyResolutionManagement {
    repositoriesMode.set(RepositoriesMode.FAIL_ON_PROJECT_REPOS)
    repositories {
        google()
        mavenCentral()
        maven { url = uri("https://jitpack.io") }
    }
}
rootProject.name = "herald-unity-bridge-check"
