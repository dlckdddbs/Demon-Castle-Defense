using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DemonCastle.EditorTools
{
    // 9강 기준 웹 빌드: 강의 설정 적용 → 저장소 루트의 web 폴더를 비우고 → Build Settings 씬으로 Web 빌드 → 파일 용량 기록
    // (해시 파일명이라 비우지 않으면 예전 파일이 남는다. 가장 큰 파일은 Cloudflare 제한 25MiB보다 작아야 한다)
    // 메뉴: Tools > 웹 빌드 (web 폴더)
    // 배치: -executeMethod DemonCastle.EditorTools.WebBuild.Build -quit
    public static class WebBuild
    {
        const string OutputDir = "web";

        [MenuItem("Tools/웹 빌드 (web 폴더)")]
        public static void Build()
        {
            ProjectSetup.Apply();
            if (Directory.Exists(OutputDir)) Directory.Delete(OutputDir, true);

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);

            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("[WebBuild] 실패: " + report.summary.result + " errors=" + report.summary.totalErrors);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            long total = 0;
            foreach (string file in Directory.GetFiles(OutputDir, "*", SearchOption.AllDirectories))
            {
                long size = new FileInfo(file).Length;
                total += size;
                if (size > 100 * 1024) Debug.Log("[WebBuild] " + file.Replace('\\', '/') + "  " + (size / 1024f / 1024f).ToString("F2") + " MB");
            }
            Debug.Log("[WebBuild] 완료: 씬 " + string.Join(", ", scenes.Select(Path.GetFileNameWithoutExtension))
                      + " / web 폴더 합계 " + (total / 1024f / 1024f).ToString("F2") + " MB / 빌드 시간 " + report.summary.totalTime);
        }
    }
}
