using TMPro;
using UnityEngine;

namespace DemonCastle
{
    // 처치 골드 "+5"처럼 맵 위에 잠깐 떠올랐다 사라지는 글자
    public class FloatingText : MonoBehaviour
    {
        public TMP_Text text;
        public float riseSpeed = 0.9f;   // 칸/초
        public float lifetime = 0.8f;

        float age;
        Color baseColor;

        public void Show(string message, Color color)
        {
            age = 0f;   // 풀에서 다시 나온 글자
            text.text = message;
            baseColor = color;
            text.color = color;
        }

        void Update()
        {
            age += Time.deltaTime;
            transform.position += Vector3.up * riseSpeed * Time.deltaTime;
            Color c = baseColor;
            c.a = Mathf.Clamp01(1f - age / lifetime);
            text.color = c;
            if (age >= lifetime) ObjectPool.Release(this);
        }
    }
}
