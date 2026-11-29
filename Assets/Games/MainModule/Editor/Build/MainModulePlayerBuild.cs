using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using XFABManager;
using FileInfo = System.IO.FileInfo;

[InitializeOnLoad]
public static class MainModulePlayerBuild
{
    private const string ModuleName = "MainModule";
    private const string ModulePath = "Assets/Games/MainModule/MainModule.asset";
    private const BuildTarget Target = BuildTarget.StandaloneWindows64;
    private const double BundleCallbackTimeoutSeconds = 60d;
    private static Action<bool> _finishPendingBuild;
    private static bool _bundleBuildCompleted;
    private static double _bundleCallbackDeadline;

    static MainModulePlayerBuild() => BuildPlayerWindow.RegisterBuildPlayerHandler(BuildFromWindow);

    public static void BuildFromWindow(BuildPlayerOptions options)
    {
        if (options.target != Target || options.subtarget == (int)StandaloneBuildSubtarget.Server
            || (options.options & BuildOptions.BuildScriptsOnly) != 0)
        {
            BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
            return;
        }

        RunBuild(options, batchMode: false);
    }

    // Run via -batchmode -buildTarget Win64 -executeMethod MainModulePlayerBuild.BuildWindows
    // -snakeBuildOutput <file.exe> [-snakeDevelopment]. This method exits the batch process.
    public static void BuildWindows()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("BuildWindows is a batch entry point.");
        try
        {
            var args = Environment.GetCommandLineArgs();
            if (args.Contains("-quit"))
                throw new ArgumentException("Omit -quit so Unity can run the XFAB build callback.");

            var outputIndex = Array.IndexOf(args, "-snakeBuildOutput") + 1;
            if (outputIndex == 0 || outputIndex == args.Length
                || !string.Equals(Path.GetExtension(args[outputIndex]), ".exe", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Specify -snakeBuildOutput <file.exe>.");

            RunBuild(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = Path.GetFullPath(args[outputIndex]),
                target = Target,
                targetGroup = BuildTargetGroup.Standalone,
                subtarget = (int)StandaloneBuildSubtarget.Player,
                options = args.Contains("-snakeDevelopment") ? BuildOptions.Development : BuildOptions.None
            }, batchMode: true);
        }
        catch (Exception exception)
        {
            ReportFailure(exception, batchMode: true);
        }
    }

    private static void RunBuild(BuildPlayerOptions options, bool batchMode)
    {
        try
        {
            if (_finishPendingBuild != null || BuildPipeline.isBuildingPlayer)
                throw new BuildFailedException("A player build is already in progress.");

            var project = AssetDatabase.LoadAssetAtPath<XFABProject>(ModulePath);
            if (!project || project.name != ModuleName || !project.isCopyToStreamingAssets)
                throw new BuildFailedException("MainModule must be configured to copy AssetBundles to StreamingAssets.");

            var startedAt = DateTime.UtcNow;
            _bundleBuildCompleted = false;
            ProjectBuild.Build(project, Target, revealInFinder: false);
            _finishPendingBuild = succeeded => FinishBuild(options, project, startedAt, succeeded, batchMode);
            _bundleCallbackDeadline = EditorApplication.timeSinceStartup + BundleCallbackTimeoutSeconds;
            // XFAB builds on the next delayCall and dispatches its success callback on the following one.
            EditorApplication.delayCall += AfterBundleBuild;
            EditorApplication.update += CheckBundleCallbackTimeout;
        }
        catch (Exception exception)
        {
            ReportFailure(exception, batchMode);
        }
    }

    private static void AfterBundleBuild()
    {
        // The synchronous XFAB build may take longer than the callback timeout.
        _bundleCallbackDeadline = EditorApplication.timeSinceStartup + BundleCallbackTimeoutSeconds;
        EditorApplication.delayCall += CompletePendingBuild;
    }

    private static void CheckBundleCallbackTimeout()
    {
        // A thrown exception in another delayCall may prevent our continuation from running.
        if (EditorApplication.timeSinceStartup >= _bundleCallbackDeadline) CompletePendingBuild();
    }

    private static void CompletePendingBuild()
    {
        EditorApplication.delayCall -= AfterBundleBuild;
        EditorApplication.delayCall -= CompletePendingBuild;
        EditorApplication.update -= CheckBundleCallbackTimeout;
        var finish = _finishPendingBuild;
        _finishPendingBuild = null;
        finish?.Invoke(_bundleBuildCompleted);
    }

    private static void FinishBuild(BuildPlayerOptions options, XFABProject project, DateTime startedAt,
        bool succeeded, bool batchMode)
    {
        try
        {
            if (!succeeded) throw new BuildFailedException("The MainModule AssetBundle build did not complete.");

            options.assetBundleManifestPath = ValidateStagedBundles(project, startedAt);
            if (!batchMode)
            {
                BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(options.locationPathName));
            var result = BuildPipeline.BuildPlayer(options).summary.result;
            if (result != BuildResult.Succeeded) throw new BuildFailedException($"Windows player build ended with {result}.");
            Debug.Log($"Windows player build succeeded: {options.locationPathName}");
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            ReportFailure(exception, batchMode);
        }
    }

    private static string ValidateStagedBundles(XFABProject project, DateTime startedAt)
    {
        var platform = Target.ToString();
        var stagedDirectory = Path.Combine(Application.streamingAssetsPath, ModuleName, platform);
        var manifest = RequireFile(stagedDirectory, XFABConst.project_build_info);
        if (manifest.LastWriteTimeUtc < startedAt)
            throw new BuildFailedException("The staged MainModule manifest came from an earlier build.");

        var buildInfo = JsonUtility.FromJson<ProjectBuildInfo>(File.ReadAllText(manifest.FullName));
        if (buildInfo?.bundleInfos == null || buildInfo.projectName != ModuleName || buildInfo.suffix != project.suffix
            || !buildInfo.bundleInfos.Any(bundle => bundle.bundleName.EndsWith(project.suffix, StringComparison.Ordinal)))
            throw new BuildFailedException("The staged MainModule manifest has no valid AssetBundle list.");

        foreach (var bundle in buildInfo.bundleInfos)
        {
            var file = RequireFile(stagedDirectory, bundle.bundleName);
            if (file.Length != bundle.bundleSize)
                throw new BuildFailedException($"The staged MainModule file has an unexpected size: {file.Name}");
        }

        RequireFile(stagedDirectory, platform);
        RequireFile(stagedDirectory, XFABConst.asset_bundle_mapping_upgrade);
        var suffix = RequireFile(stagedDirectory, XFABConst.bundles_suffix_info);
        if (File.ReadAllText(suffix.FullName) != project.suffix)
            throw new BuildFailedException("The staged MainModule bundle suffix does not match the module settings.");

        return RequireFile(stagedDirectory, platform + ".manifest").FullName;
    }

    private static FileInfo RequireFile(string directory, string name)
    {
        if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name)
            throw new BuildFailedException($"Invalid MainModule build file name: {name}");
        var file = new FileInfo(Path.Combine(directory, name));
        if (!file.Exists || file.Length == 0)
            throw new BuildFailedException($"Missing or empty MainModule build file: {file.FullName}");
        return file;
    }

    private static void ReportFailure(Exception exception, bool batchMode)
    {
        if (exception is not BuildPlayerWindow.BuildMethodException || !string.IsNullOrEmpty(exception.Message))
            Debug.LogException(exception);
        if (batchMode) EditorApplication.Exit(1);
    }

    public sealed class BundleBuildPostprocessor : IPostprocessBuildProject
    {
        public void OnPostprocess(string projectName, string outputPath, BuildTarget buildTarget)
        {
            if (_finishPendingBuild != null && projectName == ModuleName && buildTarget == Target)
                _bundleBuildCompleted = true;
        }
    }
}
