using UnityEngine;

namespace DemonCastle
{
    // 그림 한 장씩 넘기는 애니메이션 한 동작 (대기, 공격 등).
    // 에테르 AI 시트를 잘라 만든 낱장 그림을 순서대로 넣는다. 재생은 SpriteAnimator가 한다.
    [CreateAssetMenu(menuName = "DemonCastle/Sprite Anim", fileName = "Anim_")]
    public class SpriteAnimData : ScriptableObject
    {
        public Sprite[] frames;
        [Min(1f)] public float fps = 10f;
        public bool loop = true;
        [Tooltip("이 프레임이 화면에 나오는 순간 이벤트를 보낸다 (예: 활시위를 놓는 순간). -1이면 없음")]
        public int eventFrame = -1;

        public float Duration => frames == null || frames.Length == 0 ? 0f : frames.Length / fps;
    }
}
