using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DemonCastle
{
    // 자주 생기고 사라지는 것(화살, 떠오르는 글자)을 지우지 않고 꺼 두었다가 다시 쓴다 (12/14).
    // 웹(WebGL)에서 만들고 지우기를 반복하면 가비지 수집으로 잠깐씩 멈추기 때문.
    //   Get     : 꺼 둔 것이 있으면 켜서(위치·회전·크기를 새로 만든 것처럼 맞춰) 돌려주고, 없으면 프리팹으로 새로 만든다
    //   Release : 끄고 다음에 쓰게 둔다 (풀에서 나온 것이 아니면 그냥 지운다)
    // 씬이 바뀌면 꺼 둔 것도 함께 사라지므로 목록을 비운다.
    public static class ObjectPool
    {
        static readonly Dictionary<int, Stack<Component>> free = new Dictionary<int, Stack<Component>>();
        static readonly Dictionary<int, int> prefabOf = new Dictionary<int, int>();   // 만든 것 → 프리팹

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            free.Clear();
            prefabOf.Clear();
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        static void OnSceneUnloaded(Scene _)
        {
            free.Clear();
            prefabOf.Clear();
        }

        public static T Get<T>(T prefab, Vector3 position, Quaternion rotation) where T : Component
        {
            int key = prefab.GetInstanceID();
            if (free.TryGetValue(key, out Stack<Component> stack))
                while (stack.Count > 0)
                {
                    Component c = stack.Pop();
                    if (c == null) continue;
                    c.transform.SetPositionAndRotation(position, rotation);
                    // 크기도 새로 만든 것처럼 프리팹 크기로 (해골 궁수가 줄여 쓴 화살이 인간 궁수에게 작은 채로 가지 않게)
                    c.transform.localScale = prefab.transform.localScale;
                    c.gameObject.SetActive(true);
                    return (T)c;
                }
            T made = Object.Instantiate(prefab, position, rotation);
            prefabOf[made.GetInstanceID()] = key;
            return made;
        }

        public static void Release(Component c)
        {
            if (c == null) return;
            if (!prefabOf.TryGetValue(c.GetInstanceID(), out int key)) { Object.Destroy(c.gameObject); return; }
            if (!c.gameObject.activeSelf) return;   // 이미 돌려받음
            c.gameObject.SetActive(false);
            if (!free.TryGetValue(key, out Stack<Component> stack)) free[key] = stack = new Stack<Component>();
            stack.Push(c);
        }

        // 테스트용: 꺼 두고 기다리는 수
        public static int FreeCount
        {
            get
            {
                int n = 0;
                foreach (Stack<Component> s in free.Values) n += s.Count;
                return n;
            }
        }
    }
}
