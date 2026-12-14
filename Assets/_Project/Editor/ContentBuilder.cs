using UnityEditor;
using UnityEngine;

namespace DemonCastle.EditorTools
{
    // 12/14 콘텐츠 한 번에: 타워 8종 → 인간 병종·장비 → 마왕 간부 → 스테이지 5개 → 로비 → 전투 화면(덱 바꾸기·건설 메뉴·시너지 안내)
    // 메뉴: Tools > 콘텐츠 전부 다시 만들기 / 배치: -executeMethod DemonCastle.EditorTools.ContentBuilder.BuildAll
    public static class ContentBuilder
    {
        [MenuItem("Tools/콘텐츠 전부 다시 만들기")]
        public static void BuildAll()
        {
            TowerCatalogBuilder.Build();
            GeneralCatalogBuilder.Build();
            StageCatalogBuilder.Build();   // 안에서 HumanCatalogBuilder.Build
            LobbyBuilder.Build();
            GameDeckBuilder.Build();
            AssetDatabase.SaveAssets();
            Debug.Log("[Content] 콘텐츠 전부 다시 만들기 완료");
        }
    }
}
