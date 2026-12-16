using UnityEngine;

namespace DemonCastle
{
    // 해골 궁수 타워 위에 서 있는 궁수 한 명.
    // 두 명이 각자 따로 움직인다: 자기 사거리 안에 인간이 먼저 들어오면 먼저 쏘고, 재장전도 각자 한다.
    // 공격 동작에서 활시위를 놓는 프레임(eventFrame)에 화살이 나간다.
    public class TowerArcher : MonoBehaviour
    {
        public SpriteAnimator body;
        public SpriteAnimData idle;
        public SpriteAnimData attack;
        [Tooltip("그림이 오른쪽을 볼 때 화살이 나가는 위치 (발 기준, 칸)")]
        public Vector2 muzzleOffset = new Vector2(0.39f, 0.32f);
        // 12/16 사용자: "화살이 활에서 나가게". muzzleOffset(당긴 화살촉 = 활 앞 끝)에서 이만큼 뒤가 활 손잡이(손).
        //   화살은 손잡이에서 쏘는 방향으로 이만큼 화살촉을 내민 채 나간다 → 옆으로 쏘면 예전과 같은 자리, 위·아래로 쏴도 화살대가 활을 지난다
        //   (예전에는 화살촉을 활 앞 끝에 고정해서 위로 쏘면 화살이 활 앞 허공에 매달린 것처럼 보였다).
        [Tooltip("활 손잡이 → 화살촉 거리 (칸, 월드). 쏘기 그림 f10에서 손 가운데 x50 → 활 앞 끝 x55 = 5px x 0.9 / 128")]
        [Min(0f)] public float nockLead = 0.035f;

        ArcherTower tower;
        HumanUnit target;
        float cooldown;
        bool shooting;

        public bool FacingLeft => body != null && body.Renderer != null && body.Renderer.flipX;

        void Awake()
        {
            if (body == null) body = GetComponent<SpriteAnimator>();
            body.EventFrame += OnEventFrame;
            body.Finished += OnFinished;
        }

        public void Init(ArcherTower owner, float firstDelay)
        {
            tower = owner;
            cooldown = firstDelay;
            shooting = false;
            target = null;
            // 두 궁수의 숨쉬기 동작이 똑같이 움직이지 않게 시작 지점을 엇갈린다
            body.Play(idle, true, Random.value * idle.Duration);
        }

        void Update()
        {
            if (tower == null || tower.Data == null) return;
            StageManager stage = StageManager.Instance;
            if (stage == null || stage.IsOver) return;

            cooldown -= Time.deltaTime;

            // 쏘는 중이면 화살을 놓기 전까지 대상이 죽거나 사거리를 벗어날 때만 다시 고른다
            if (!shooting || !tower.IsValidTarget(target, transform.position))
                target = tower.FindTarget(transform.position);
            if (target == null) return;

            Face(target.transform.position);

            if (!shooting && cooldown <= 0f)
            {
                shooting = true;
                cooldown = tower.AttackInterval;
                body.Play(attack, true);
            }
        }

        void Face(Vector2 point)
        {
            body.Renderer.flipX = point.x < transform.position.x;   // 그림은 오른쪽을 보고 있음
        }

        Vector2 Muzzle => (Vector2)transform.position + new Vector2(FacingLeft ? -muzzleOffset.x : muzzleOffset.x, muzzleOffset.y);
        // 활 손잡이 = 활 앞 끝에서 nockLead만큼 등 쪽 (자동 테스트도 이 자리로 막 놓은 화살을 찾는다)
        public Vector2 BowGrip => Muzzle - new Vector2(FacingLeft ? -nockLead : nockLead, 0f);

        void OnEventFrame(SpriteAnimData anim)
        {
            if (anim != attack || tower == null) return;
            if (StageManager.Instance == null || StageManager.Instance.IsOver) return;
            if (!tower.IsValidTarget(target, transform.position)) target = tower.FindTarget(transform.position);
            if (target == null) return;   // 쏠 대상이 사라지면 빈 시위만 당긴 셈
            Face(target.transform.position);
            tower.Shoot(BowGrip, target, nockLead);
        }

        void OnFinished(SpriteAnimData anim)
        {
            if (anim != attack) return;
            shooting = false;
            body.Play(idle, true);
        }
    }
}
