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
    }
}
