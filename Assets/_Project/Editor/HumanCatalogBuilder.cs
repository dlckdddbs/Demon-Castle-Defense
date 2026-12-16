using UnityEditor;
using UnityEngine;

namespace DemonCastle.EditorTools
{
    // 12/14 인간과 장비 (Docs/GDD_v2.3.md 7.3): 장비 하나를 든 인간이 그 장비를 떨어뜨린다.
    //   방패병 → 방패 (그대로) / 검병 → 검 / 궁수병 → 활 / 총병(새로) → 총
    //   총병: 원거리, 골렘을 멀리서 쏜다. 12/15 자기 그림이 생겼다(HumanBuilder가 Gunman 애니메이션·총알을 넣는다).
    //         그 그림이 아직 없을 때만 궁수병 그림을 푸른 잿빛으로 칠해 쓴다.
    //   정예 방패병(새로): 방패병 그림을 금빛으로 칠하고 1.2배 크게. 마법사 +50%, 저주 안 걸림, 고치 체력 감소 절반. 방패를 꼭 떨어뜨린다.
    //   창병(12/15 새로): 근접, 창이 길어 골렘과 조금 떨어져서 찌른다(공격 그림의 창끝 = HumanUnit.Reach). 창 장비가 없어서 떨어뜨리는 것 없음.
    //         수치는 검병(30, 방어 0)과 방패병(55, 방어 3) 사이의 임시 값 ★
    // 새 병종 수치는 매번 덮어쓴다 (조정은 여기서). 떨어뜨리는 확률은 임시 값 ★ (기획서 15장 열린 문제).
    // 메뉴: Tools > 인간 병종·장비 넣기 / 배치: -executeMethod DemonCastle.EditorTools.HumanCatalogBuilder.Build
    public static class HumanCatalogBuilder
    {
        const string HumanDir = "Assets/_Project/Data/Humans";
        const string EquipDir = "Assets/_Project/Data/Equipment";

        [MenuItem("Tools/인간 병종·장비 넣기")]
        public static void Build()
        {
            EquipmentData shield = Load<EquipmentData>(EquipDir + "/Equip_Shield.asset");
            EquipmentData sword = Load<EquipmentData>(EquipDir + "/Equip_Sword.asset");
            EquipmentData bow = Load<EquipmentData>(EquipDir + "/Equip_Bow.asset");
            EquipmentData gun = Load<EquipmentData>(EquipDir + "/Equip_Gun.asset");
            HumanData clubman = Load<HumanData>(HumanDir + "/Human_Clubman.asset");
            HumanData footman = Load<HumanData>(HumanDir + "/Human_Footman.asset");
            HumanData archer = Load<HumanData>(HumanDir + "/Human_Archer.asset");
            HumanData shieldman = Load<HumanData>(HumanDir + "/Human_Shieldman.asset");

            Rewards(clubman, 3, null, 0f);
            Rewards(footman, 4, sword, 0.15f);
            Rewards(archer, 5, bow, 0.25f);
            Rewards(shieldman, 6, shield, 0.27f);

            Human("Human_Gunman", h =>
            {
                bool ownArt = h.walk != null && h.walk.name.StartsWith("Anim_Gunman");
                if (!ownArt) CopyArt(archer, h);
                h.id = "gunman"; h.displayName = "총병";
                h.maxHp = 32; h.armor = 1; h.moveSpeed = 0.62f; h.castleDamage = 1; h.goldReward = 7;   // 속도 = HumanBuilder.GunNew
                h.ranged = true; h.attackDamage = 7; h.attackInterval = 1.8f; h.attackRange = 3f;
                h.dropItem = gun; h.dropChance = 0.26f;
                h.tint = ownArt ? Color.white : new Color(0.66f, 0.74f, 0.98f);
                h.sizeScale = 1f;
                h.elite = false;
                h.placeholderColor = new Color(0.36f, 0.4f, 0.55f);
            });
            Human("Human_Spearman", h =>
            {
                h.id = "spearman"; h.displayName = "창병";
                h.maxHp = 38; h.armor = 1; h.moveSpeed = 0.62f; h.castleDamage = 1; h.goldReward = 5;    // 속도 = HumanBuilder.SpearNew
                h.ranged = false; h.attackDamage = 6; h.attackInterval = 1.3f; h.attackRange = 0f;
                h.dropItem = null; h.dropChance = 0f;
                h.tint = Color.white;
                h.sizeScale = 1f;
                h.elite = false;
                h.placeholderColor = new Color(0.5f, 0.38f, 0.3f);
            });
            Human("Human_EliteShieldman", h =>
            {
                CopyArt(shieldman, h);
                h.id = "elite_shieldman"; h.displayName = "정예 방패병";
                h.maxHp = 160; h.armor = 4; h.moveSpeed = 0.42f; h.castleDamage = 3; h.goldReward = 20;
                h.ranged = false; h.attackDamage = 9; h.attackInterval = 1.2f;
                h.dropItem = shield; h.dropChance = 1f;
                h.tint = new Color(1f, 0.86f, 0.55f);
                h.sizeScale = 1.2f;
                h.elite = true;
                h.placeholderColor = new Color(0.85f, 0.7f, 0.35f);
            });
            AssetDatabase.SaveAssets();
            Debug.Log("[Humans] 검·활·총 떨어뜨리기, 총병·정예 방패병·창병 준비 완료");
        }

        static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) Debug.LogError("[Humans] 없음: " + path);
            return a;
        }

        static void Rewards(HumanData h, int gold, EquipmentData item, float chance)
        {
            if (h == null) return;
            h.goldReward = gold;
            h.dropItem = item;
            h.dropChance = chance;
            EditorUtility.SetDirty(h);
        }

        static void CopyArt(HumanData from, HumanData to)
        {
            to.walk = from.walk; to.walkUp = from.walkUp; to.walkDown = from.walkDown;
            to.attack = from.attack; to.idle = from.idle;
            to.placeholderSize = from.placeholderSize;
        }

        static void Human(string file, System.Action<HumanData> set)
        {
            string path = HumanDir + "/" + file + ".asset";
            var h = AssetDatabase.LoadAssetAtPath<HumanData>(path);
            if (h == null)
            {
                h = ScriptableObject.CreateInstance<HumanData>();
                AssetDatabase.CreateAsset(h, path);
            }
            set(h);
            EditorUtility.SetDirty(h);
        }
    }
}
