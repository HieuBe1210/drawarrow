#if UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace DrawArrow.Editor
{
    static class IosTrackingBuild
    {
        [PostProcessBuild(999)]
        static void AddTrackingFramework(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            string frameworkTarget = project.GetUnityFrameworkTargetGuid();
            project.AddFrameworkToProject(frameworkTarget, "AppTrackingTransparency.framework", true);
            // Keep Firebase Analytics' Objective-C classes in the linked iOS binary.
            project.AddBuildProperty(frameworkTarget, "OTHER_LDFLAGS", "$(inherited)");
            project.AddBuildProperty(frameworkTarget, "OTHER_LDFLAGS", "-ObjC");
            project.WriteToFile(projectPath);
        }
    }
}
#endif
