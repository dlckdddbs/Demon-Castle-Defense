using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    // 봉인 해제 화면의 한 줄: 타워 아이콘, 장비 개조 이름·설명, 상태(잠김 / 해제됨 / 준비 중)와 해제 버튼
    public class ModRow : MonoBehaviour
    {
        public Image frame;
        public Image icon;
        public TMP_Text titleText;
        public TMP_Text bodyText;
        public Button button;
        public TMP_Text buttonLabel;

        public TowerData Tower { get; set; }

        static readonly Color LockedFrame = new Color32(43, 34, 54, 255);
        static readonly Color OpenFrame = new Color32(34, 52, 58, 255);

        public void Show(PlayerProfile profile)
        {
            TowerData t = Tower;
            icon.sprite = t.icon;
            icon.color = t.icon != null ? Color.white : t.placeholderColor;
            icon.preserveAspect = true;

            if (!t.HasMod || !DeckRules.IsPlayable(t))
            {
                titleText.text = t.displayName + "  <color=#8A7F99>준비 중</color>";
                bodyText.text = t.HasMod
                    ? "<color=#8A7F99>C " + t.equipmentMod.displayName + " (" + t.modEquipment.displayName + "): 타워가 완성되면 풀 수 있다</color>"
                    : "<color=#8A7F99>이 타워의 장비 개조는 아직 없다</color>";
                SetButton("준비 중", false);
                frame.color = LockedFrame;
                return;
            }

            string item = t.modEquipment.displayName;
            bool open = EquipmentRules.IsUnlocked(profile, t);
            int have = EquipmentRules.Count(profile, t.modEquipment.id);
            titleText.text = t.displayName + "  <color=#ADE6EA>C " + t.equipmentMod.displayName + "</color>";
            bodyText.text = t.equipmentMod.description.Replace(".\n", ". ").Replace("\n", ", ")
                + (open
                    ? "\n<color=#ADE6EA>해제됨: 전투에서 Lv3일 때 " + item + " " + t.modCost + "개로 개조</color>"
                    : "\n<color=#C4BAD6>잠김: " + item + " " + t.modUnlockCost + "개로 봉인 해제 (지금 " + have + "개)</color>");
            frame.color = open ? OpenFrame : LockedFrame;
            if (open) SetButton("해제됨", false);
            else SetButton("봉인 해제\n<size=70%>" + item + " " + t.modUnlockCost + "</size>", EquipmentRules.CanUnlockInLobby(profile, t));
        }

        void SetButton(string label, bool interactable)
        {
            buttonLabel.text = label;
            button.interactable = interactable;
        }
    }
}
