using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DemonCastle
{
    public class PausePanel : MonoBehaviour
    {
        public Button continueButton;
        public Button lobbyButton;
        public bool IsOpen => gameObject.activeSelf;

        StageManager stage;
        bool initialized;

        public void Initialize(StageManager owner)
        {
            stage = owner;
            if (initialized) return;
            initialized = true;
            continueButton.onClick.AddListener(Continue);
            lobbyButton.onClick.AddListener(ReturnToLobby);
        }

        public void Open(StageManager owner)
        {
            if (owner == null || owner.IsOver || owner.State == StageState.ReviveOffer || GameSpeed.Held) return;
            Initialize(owner);
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            GameSpeed.SetPaused(true);
        }

        public void Continue()
        {
            gameObject.SetActive(false);
            GameSpeed.SetPaused(false);
        }

        public void ReturnToLobby()
        {
            if (stage == null) return;
            gameObject.SetActive(false);
            stage.GoToLobby();
        }

        // 에디터에서도 같은 창을 만들어 Game 씬에 저장한다. 이전 씬에는 HUD가 자동으로 추가한다.
        public static PausePanel Create(Transform parent, TMP_FontAsset font)
        {
            Image dim = UIKit.Panel(parent, "PausePanel", UIKit.DimColor);
            UIKit.Stretch(dim.rectTransform);
            Image box = UIKit.Panel(dim.transform, "Box", UIKit.Hex("#2B2236"));
            UIKit.Place(box.rectTransform, Vector2.zero, new Vector2(520f, 300f));

            var title = UIKit.Label(box.transform, "Title", "설정", 34f, UIKit.Hex("#FFD166"));
            UIKit.Place(title.rectTransform, new Vector2(0f, 96f), new Vector2(440f, 48f));
            var detail = UIKit.Label(box.transform, "Detail", "게임이 일시정지되었습니다", 20f, UIKit.Hex("#C9B8E8"));
            UIKit.Place(detail.rectTransform, new Vector2(0f, 48f), new Vector2(440f, 32f));

            Button resume = UIKit.Button(box.transform, "Continue", "계속하기", 27f, UIKit.Hex("#8B6335"), out _);
            UIKit.Place((RectTransform)resume.transform, new Vector2(0f, -20f), new Vector2(360f, 62f));
            Button lobby = UIKit.Button(box.transform, "Lobby", "로비로 가기", 25f, UIKit.Hex("#51405E"), out _);
            UIKit.Place((RectTransform)lobby.transform, new Vector2(0f, -96f), new Vector2(360f, 58f));
            if (font != null)
                foreach (TMP_Text text in dim.GetComponentsInChildren<TMP_Text>(true)) text.font = font;

            PausePanel panel = dim.gameObject.AddComponent<PausePanel>();
            panel.continueButton = resume;
            panel.lobbyButton = lobby;
            panel.gameObject.SetActive(false);
            return panel;
        }
    }
}
