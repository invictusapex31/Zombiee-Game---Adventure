using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Wildbrush.Editor
{
    /// <summary>Project set-up and the Linux build, so both can be repeated.</summary>
    public static class BuildTools
    {
        private const string Scene = "Assets/Scenes/World.unity";

        [MenuItem("Wildbrush/Set Up Project")]
        public static void SetUp()
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
            PlayerSettings.productName = "Wildbrush";
            PlayerSettings.companyName = "Wildbrush Studio";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Standalone, "org.wildbrush.wildbrush");
            PlayerSettings.colorSpace = ColorSpace.Gamma; // the sketch mixes its colours as written
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            AssetDatabase.SaveAssets();
        }

        /// <summary>The build for a browser, in Builds/web.</summary>
        [MenuItem("Wildbrush/Build Web")]
        public static void BuildWeb()
        {
            SetUp();
            var web = UnityEditor.Build.NamedBuildTarget.WebGL;
            PlayerSettings.WebGL.template = "PROJECT:Wildbrush";
            // A plain static host sends no Content-Encoding, so the loader unpacks by itself.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
            // A broken save is caught and starts a new world, so exceptions must work.
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.maximumMemorySize = 2048;
            PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.Medium);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });

            // Another folder by argument, so that a check does not replace the published build.
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-webFolder");
            string folder = Path.GetFullPath(at >= 0 && at + 1 < args.Length ? args[at + 1] : "Builds/web");
            if (Directory.Exists(folder)) Directory.Delete(folder, true); // hashed names would pile up
            Directory.CreateDirectory(folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = folder,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            Debug.Log($"Build {report.summary.result}: {report.summary.totalErrors} errors");
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Web build failed");

            // The page counts the download in megabytes.
            long bytes = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(folder, "Build"))) bytes += new FileInfo(file).Length;
            string page = Path.Combine(folder, "index.html");
            File.WriteAllText(page, File.ReadAllText(page).Replace("__MEGABYTES__",
                (bytes / 1e6).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)));
            Debug.Log($"Web build: {bytes} bytes to download");
        }

        [MenuItem("Wildbrush/Build Linux")]
        public static void BuildLinux()
        {
            SetUp();
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-linuxFolder");
            // The other builds may be in use.
            string folder = Path.GetFullPath(at >= 0 && at + 1 < args.Length ? args[at + 1] : "Builds/alive");
            Directory.CreateDirectory(folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = Path.Combine(folder, "Wildbrush.x86_64"),
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.None
            });
            Debug.Log($"Build {report.summary.result}: {report.summary.totalErrors} errors, " +
                      $"{report.summary.totalSize / (1024 * 1024)} MB");
            if (report.summary.result != BuildResult.Succeeded) throw new System.Exception("Linux build failed");
        }
    }
}
