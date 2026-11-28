using System;
using System.Collections;
using UnityEngine;

namespace Blindspot
{
    /// <summary>
    /// Portas dianteiras do carro (peças "Door_L"/"Door_R" do FBX, pivô na dobradiça). Cada porta gira em torno do eixo
    /// dobradiça → empty "Door_X_Axis" (gravado pelo builder no espaço do pai, com o sinal que joga a porta para FORA).
    /// "DoorPoint_X" é onde o jogador para do lado de fora para abrir e entrar (VehicleDriver).
    /// L = lado esquerdo do carro = motorista.
    /// </summary>
    public class VehicleDoors : MonoBehaviour
    {
        [Serializable]
        public class Door
        {
            public Transform door;
            [Tooltip("Eixo da dobradiça no espaço do pai da porta.")] public Vector3 axis = Vector3.up;
            [Tooltip("+1/-1: sentido que abre a porta para fora.")] public float sign = 1f;
            [Tooltip("Onde o jogador fica do lado de fora para abrir/entrar.")] public Transform approach;
            [NonSerialized] public Quaternion rest;
            [NonSerialized] public float amount;
            [NonSerialized] public Coroutine swing;
        }

        [SerializeField] Door left = new Door();
        [SerializeField] Door right = new Door();
        [SerializeField] float openAngle = 58f;

        void Awake()
        {
            foreach (Door d in new[] { left, right })
                if (d.door != null) d.rest = d.door.localRotation;
        }

        public Door Get(bool leftSide) => leftSide ? left : right;
        public bool Has(bool leftSide) { Door d = Get(leftSide); return d.door != null && d.approach != null; }

        public void Set(bool leftSide, float amount)
        {
            Door d = Get(leftSide);
            if (d.door == null) return;
            d.amount = Mathf.Clamp01(amount);
            d.door.localRotation = Quaternion.AngleAxis(d.sign * openAngle * d.amount, d.axis) * d.rest;
        }

        /// <summary>Abre (1) ou fecha (0) a porta em `duration` s, com aceleração suave e o som de porta no fim do fechamento.</summary>
        public void Swing(bool leftSide, float to, float duration)
        {
            Door d = Get(leftSide);
            if (d.door == null) return;
            if (d.swing != null) StopCoroutine(d.swing);
            d.swing = StartCoroutine(SwingRoutine(leftSide, d, to, duration));
        }

        IEnumerator SwingRoutine(bool leftSide, Door d, float to, float duration)
        {
            float from = d.amount;
            if (to > from) SoundManager.PlayAt(SoundId.BoltRack, d.door.position);         // trinco abrindo
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / duration);
                // abrindo: sai rápido e freia no batente; fechando: acelera até bater
                Set(leftSide, Mathf.Lerp(from, to, to > from ? 1f - (1f - k) * (1f - k) : k * k));
                yield return null;
            }
            Set(leftSide, to);
            if (to < from) SoundManager.PlayAt(SoundId.BarricadePlace, d.door.position);   // batida da porta
            d.swing = null;
        }
    }
}
