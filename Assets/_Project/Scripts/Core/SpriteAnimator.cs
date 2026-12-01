using System;
using UnityEngine;

namespace DemonCastle
{
    // SpriteRenderer의 그림을 SpriteAnimData 순서대로 바꿔 준다.
    // 게임 시간(Time.deltaTime)으로 돌기 때문에 일시정지·광고 중에는 멈추고 2배속이면 빨라진다.
    [RequireComponent(typeof(SpriteRenderer))]
    public class SpriteAnimator : MonoBehaviour
    {
        public SpriteAnimData startAnim;
        [Tooltip("재생 속도 배율 (둔화된 인간은 느리게 걷는다)")]
        public float speed = 1f;

        public SpriteAnimData Current { get; private set; }
        public SpriteRenderer Renderer { get; private set; }
        public float PlayTime => time;   // 지금 동작을 시작한 뒤 흐른 시간 (speed 반영)

        // 지금 보이는 프레임 번호 (0 ~ frames.Length-1)
        public int FrameIndex
        {
            get
            {
                if (Current == null || Current.frames.Length == 0) return -1;
                int n = Current.frames.Length, f = Mathf.Max(0, shownFrame);
                return Current.loop ? f % n : Mathf.Min(f, n - 1);
            }
        }

        public event Action<SpriteAnimData> EventFrame;   // eventFrame에 도달
        public event Action<SpriteAnimData> Finished;     // 반복하지 않는 동작이 끝남

        float time;
        int shownFrame = -1;     // 반복 동작은 누적 프레임 번호 (몇 바퀴째인지 포함)
        bool finished;

        void Awake()
        {
            Renderer = GetComponent<SpriteRenderer>();
        }

        void Start()
        {
            if (Current == null && startAnim != null) Play(startAnim);
        }

        // restart=false면 이미 같은 동작이 재생 중일 때 그대로 둔다. startTime으로 여러 개가 똑같이 움직이지 않게 엇갈릴 수 있다.
        public void Play(SpriteAnimData anim, bool restart = false, float startTime = 0f)
        {
            if (anim == null || anim.frames == null || anim.frames.Length == 0) return;
            if (!restart && anim == Current && !finished) return;
            if (Renderer == null) Renderer = GetComponent<SpriteRenderer>();

            Current = anim;
            time = Mathf.Max(0f, startTime);
            finished = false;
            shownFrame = Mathf.FloorToInt(time * anim.fps) - 1;   // 첫 Step에서 시작 프레임의 이벤트도 놓치지 않게
            Step(0f);
        }

        void Update()
        {
            if (Current != null && !finished) Step(Time.deltaTime * speed);
        }

        void Step(float dt)
        {
            SpriteAnimData anim = Current;
            int count = anim.frames.Length;
            time += dt;
            int frame = Mathf.FloorToInt(time * anim.fps);

            if (!anim.loop && frame >= count)
            {
                Show(anim, count - 1);
                CheckEvent(anim, count - 1);
                if (Current != anim) return;   // 이벤트 안에서 다른 동작으로 바뀜
                finished = true;
                Finished?.Invoke(anim);
                return;
            }

            if (frame == shownFrame) return;
            CheckEvent(anim, frame);
            if (Current != anim) return;   // 이벤트 안에서 다른 동작으로 바뀜
            Show(anim, frame % count);
        }

        // 배속이 빨라 프레임을 건너뛰어도 이벤트 프레임을 지나쳤으면 한 번 보낸다
        void CheckEvent(SpriteAnimData anim, int frame)
        {
            int ev = anim.eventFrame;
            int previous = shownFrame;
            shownFrame = frame;
            if (ev < 0 || ev >= anim.frames.Length || EventFrame == null) return;

            int count = anim.frames.Length;
            for (int f = previous + 1; f <= frame; f++)
            {
                if ((anim.loop ? f % count : f) == ev)
                {
                    EventFrame.Invoke(anim);
                    if (Current != anim) return;
                }
            }
        }

        void Show(SpriteAnimData anim, int index)
        {
            Renderer.sprite = anim.frames[Mathf.Clamp(index, 0, anim.frames.Length - 1)];
        }
    }
}
