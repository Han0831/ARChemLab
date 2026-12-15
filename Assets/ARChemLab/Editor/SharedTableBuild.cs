#if UNITY_IOS
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace ARChemLab.Editor
{
    // The two local-network entries the user approved for shared tables, and Apple's framework behind them.
    public static class SharedTableBuild
    {
        [PostProcessBuild(100)]
        public static void Configure(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string plistPath = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(plistPath);
            plist.root.SetString("NSLocalNetworkUsageDescription", "AR ChemLab finds nearby phones so your group can share one lab bench.");
            var services = plist.root.CreateArray("NSBonjourServices");
            services.AddString("_archemlab._tcp");
            services.AddString("_archemlab._udp");
            plist.WriteToFile(plistPath);
            string projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "MultipeerConnectivity.framework", false);
            project.WriteToFile(projectPath);
        }
    }
}
#endif
