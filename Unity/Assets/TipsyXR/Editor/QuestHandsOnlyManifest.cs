using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEditor.Build;

namespace TipsyXR.Editor
{
    // Use the same Gradle callback as XR Hands so ordering is explicit.
#pragma warning disable 0618
    internal sealed class QuestHandsOnlyManifest : IPostGenerateGradleAndroidProject
#pragma warning restore 0618
    {
        private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";
        public int callbackOrder => 20;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string manifestPath = Path.Combine(path, "src", "main", "AndroidManifest.xml");
            var document = XDocument.Load(manifestPath, LoadOptions.PreserveWhitespace);
            var manifest = document.Root;
            var hands = manifest?.Elements("uses-feature").FirstOrDefault(element =>
                (string)element.Attribute(Android + "name") == "oculus.software.handtracking");
            bool permissionDeclared = manifest?.Elements("uses-permission").Any(element =>
                (string)element.Attribute(Android + "name") == "com.oculus.permission.HAND_TRACKING") ?? false;
            if (hands == null || !permissionDeclared)
                throw new BuildFailedException("The Quest manifest lacks the XR Hands feature or permission. Enable Hand Tracking Subsystem and rebuild.");

            // XR Hands defaults to optional for apps that also accept controllers.
            hands.SetAttributeValue(Android + "required", "true");
            document.Save(manifestPath, SaveOptions.DisableFormatting);
        }
    }
}
