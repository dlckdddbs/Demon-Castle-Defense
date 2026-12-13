using UnityEngine;

namespace DemonCastle
{
    // 인간에게서 약탈하는 장비 (기획서 5.2, 8장)
    [CreateAssetMenu(menuName = "DemonCastle/Equipment", fileName = "Equip_")]
    public class EquipmentData : ScriptableObject
    {
        public string id;
        public string displayName;
        public Color placeholderColor = Color.white;
        [Tooltip("떨어질 때 보이는 아이콘 (없으면 코드로 만든 임시 그림, FxSprites.EquipmentIcon)")] public Sprite icon;
    }
}
