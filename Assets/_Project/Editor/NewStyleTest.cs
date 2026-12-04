using UnityEditor;
using UnityEngine;

namespace DemonCastle.EditorTools
{
    // 새 화풍(카툰) 크기 테스트 준비: 테스트 배경 맵(넓은 1갈래 길) + 새 방패병 정지 그림 가져오기.
    //   - 방패병 그림은 Tools/cut_newstyle_test.ps1 로 만든 것 (흰 배경 제거, 지금 방패병과 같은 키 0.555칸)
    //   - 크기 비교 사진: Tools > 자동 플레이 테스트 > 새 화풍 크기 비교 (100% / 85% 두 장)
    // 배치: -executeMethod DemonCastle.EditorTools.NewStyleTest.Prepare
    public static class NewStyleTest
    {
        public const string ShieldmanPath = "Assets/_Project/Art/Test/Shieldman_NewStyle.png";
        static readonly Vector2 ShieldmanPivot = new(0.42f, 0.015f);   // 두 발과 방패 아래 끝 사이 (땅에 닿는 곳의 가운데)

        [MenuItem("Tools/새 화풍 테스트 준비 (배경 + 방패병)")]
        public static void Prepare()
        {
            MapBuilder.BuildTest();
            ArtBuilder.Import(ShieldmanPath, SpriteAlignment.Custom, ShieldmanPivot, 256);
            AssetDatabase.SaveAssets();
            Debug.Log("[NewStyle] 테스트 배경 + 방패병 준비 완료");
        }
    }
}
