using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// 강의(9강) 기준 Web 빌드 설정을 한 번에 적용한다.
// 메뉴: Tools > 프로젝트 설정 적용 (강의 기준)
// 배치 모드: Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod ProjectSetup.Apply
public static class ProjectSetup
{
    const int WebWidth = 1280;   // 가로 16:9 기본 캔버스
    const int WebHeight = 720;

    [MenuItem("Tools/프로젝트 설정 적용 (강의 기준)")]
    public static void Apply()
    {
        PlayerSettings.productName = "Demon Castle Defense";
        PlayerSettings.WSA.packageName = "DemonCastleDefense";            // 템플릿 생성 때 남은 임시 이름 정리
        PlayerSettings.WSA.applicationDescription = "Demon Castle Defense";

        // 9강 실습 1: Cloudflare 이중 압축 대응
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;

        // 9강 4.6: .wasm 용량 줄이기
        PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
        EditorUserBuildSettings.development = false;

        // 가로 웹게임 기본 화면 크기
        PlayerSettings.defaultWebScreenWidth = WebWidth;
        PlayerSettings.defaultWebScreenHeight = WebHeight;

        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);

        AssetDatabase.SaveAssets();
        Debug.Log("[ProjectSetup] 적용 완료: Web, Brotli + Decompression Fallback, Stripping Medium, " + WebWidth + "x" + WebHeight);
    }
}
