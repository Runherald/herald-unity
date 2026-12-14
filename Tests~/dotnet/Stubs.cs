// Minimal stand-ins for the Unity APIs the package calls, with Unity's signatures, so the C# compiles outside Unity.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public static class Debug
    {
        public static readonly List<string> Messages = new List<string>();
        public static void Log(object message) => Messages.Add("log: " + message);
        public static void LogWarning(object message) => Messages.Add("warning: " + message);
        public static void LogError(object message) => Messages.Add("error: " + message);
        public static void LogException(Exception exception) => Messages.Add("exception: " + exception.Message);
    }

    public struct Rect
    {
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public float x { get; set; }
        public float y { get; set; }
        public float width { get; set; }
        public float height { get; set; }
        public float yMax => y + height;
    }

    public static class Screen
    {
        // Read-only in Unity; settable here so tests can pick a screen size.
        public static int width { get; set; }
        public static int height { get; set; }
    }

    [Flags]
    public enum HideFlags { None = 0, HideAndDontSave = 61 }

    public class Object
    {
        public HideFlags hideFlags { get; set; }
        public string name { get; set; }
        public static void DontDestroyOnLoad(Object target) { }
    }

    public class Component : Object { }

    public class Behaviour : Component { }

    public class MonoBehaviour : Behaviour { }

    public sealed class GameObject : Object
    {
        public GameObject(string name) { this.name = name; }
        public T AddComponent<T>() where T : Component, new() => new T();
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SerializeField : Attribute { }

    public class AndroidJavaObject : IDisposable
    {
        public AndroidJavaObject(string className, params object[] args) { }
        public void CallStatic(string methodName, params object[] args) { }
        public T CallStatic<T>(string methodName, params object[] args) => default;
        public T GetStatic<T>(string fieldName) => default;
        public void Dispose() { }
    }

    public class AndroidJavaClass : AndroidJavaObject
    {
        public AndroidJavaClass(string className) : base(className) { }
    }

    public class AndroidJavaProxy
    {
        public AndroidJavaProxy(string javaInterface) { }
    }
}

namespace AOT
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class MonoPInvokeCallbackAttribute : Attribute
    {
        public MonoPInvokeCallbackAttribute(Type type) { }
    }
}

namespace UnityEditor
{
    public enum BuildTarget { iOS = 9, Android = 13 }

    public static class PlayerSettings
    {
        public static class iOS
        {
            public static string targetOSVersionString { get; set; } = "16.0";
        }
    }
}

namespace UnityEditor.Callbacks
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class PostProcessBuildAttribute : Attribute
    {
        public PostProcessBuildAttribute(int callbackOrder) { }
    }
}

namespace UnityEditor.Build
{
    public class BuildFailedException : Exception
    {
        public BuildFailedException(string message) : base(message) { }
    }

    public interface IOrderedCallback
    {
        int callbackOrder { get; }
    }
}

namespace UnityEditor.Android
{
    public interface IPostGenerateGradleAndroidProject : UnityEditor.Build.IOrderedCallback
    {
        void OnPostGenerateGradleAndroidProject(string path);
    }
}

namespace UnityEditor.iOS.Xcode
{
    public class PBXProject
    {
        public static string GetPBXProjectPath(string buildPath) => buildPath + "/Unity-iPhone.xcodeproj/project.pbxproj";
        public void ReadFromFile(string path) { }
        public void WriteToFile(string path) { }
        public string GetUnityFrameworkTargetGuid() => "framework";
        public string AddRemotePackageReferenceAtVersion(string url, string version) => "package";
        public void AddRemotePackageFrameworkToProject(string targetGuid, string name, string packageGuid, bool weak) { }
        public void SetBuildProperty(string targetGuid, string name, string value) { }
    }
}
