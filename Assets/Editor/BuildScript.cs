using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LaoWu.EditorTools
{
    /// <summary>Batchmode build entry points.</summary>
    public static class BuildScript
    {
        public const string WindowsOutput = "Builds/Windows/LaoWu.exe";
        public const string AndroidOutput = "Builds/Android/LaoWu.apk";

        public static void BuildWindows()
        {
            ProjectSetup.InitAll();
            Directory.CreateDirectory("Builds/Windows");

            var options = new BuildPlayerOptions
            {
                scenes = new[]
                {
                    ProjectSetup.MainMenuScenePath,
                    ProjectSetup.GameScenePath
                },
                locationPathName = WindowsOutput,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception("[LaoWu] Windows build failed: " + report.summary.result + " errors=" + report.summary.totalErrors);
            }
            Debug.Log("[LaoWu] Windows build OK: " + WindowsOutput + " size=" + report.summary.totalSize);
        }

        public static void BuildAndroid()
        {
            ProjectSetup.InitAll();
            Directory.CreateDirectory("Builds/Android");
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = false;

            var options = new BuildPlayerOptions
            {
                scenes = new[]
                {
                    ProjectSetup.MainMenuScenePath,
                    ProjectSetup.GameScenePath
                },
                locationPathName = AndroidOutput,
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception("[LaoWu] Android build failed: " + report.summary.result + " errors=" + report.summary.totalErrors);
            }
            Debug.Log("[LaoWu] Android build OK: " + AndroidOutput + " size=" + report.summary.totalSize);
        }
    }
}
