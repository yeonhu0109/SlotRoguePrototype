using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 연출 직렬 큐. 넣은 순서대로 하나씩 실행하며, 도는 동안 GameController.InputLocked == true.
    /// 동시에 재생할 연출은 코루틴 안에서 StartCoroutine으로 병렬 실행한 뒤 기다리면 된다.
    /// 코루틴이 예외를 던져도 큐가 멈추지 않는다(입력 영구 잠김 방지).
    /// </summary>
    public sealed class Sequencer : MonoBehaviour
    {
        readonly Queue<IEnumerator> queue = new Queue<IEnumerator>();
        bool running;

        public bool IsBusy => running || queue.Count > 0;

        public void Enqueue(IEnumerator routine)
        {
            queue.Enqueue(routine);
            if (!running) StartCoroutine(Run());
        }

        public void Enqueue(Action action) => Enqueue(Invoke(action));

        public void EnqueueWait(float seconds) => Enqueue(Wait(seconds));

        public void Clear()
        {
            queue.Clear();
            StopAllCoroutines();
            running = false;
        }

        IEnumerator Run()
        {
            running = true;
            while (queue.Count > 0)
            {
                var stack = new Stack<IEnumerator>();
                stack.Push(queue.Dequeue());
                while (stack.Count > 0)
                {
                    var top = stack.Peek();
                    bool moved;
                    try { moved = top.MoveNext(); }
                    catch (Exception ex)
                    {
                        Debug.LogException(ex);
                        break;
                    }
                    if (!moved) { stack.Pop(); continue; }
                    if (top.Current is IEnumerator nested) stack.Push(nested);
                    else yield return top.Current;
                }
            }
            running = false;
        }

        static IEnumerator Invoke(Action action)
        {
            action();
            yield break;
        }

        static IEnumerator Wait(float seconds)
        {
            yield return new WaitForSeconds(seconds);
        }
    }

    public static class Ease
    {
        public static float Linear(float t) => t;
        public static float InQuad(float t) => t * t;
        public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);
        public static float InOutQuad(float t) => t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
        public static float OutCubic(float t) => 1f - Mathf.Pow(1f - t, 3f);
        public static float InCubic(float t) => t * t * t;
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
        public static float OutElastic(float t)
        {
            if (t <= 0f || t >= 1f) return t;
            const float c4 = 2f * Mathf.PI / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }
    }

    public static class Tween
    {
        /// <summary>duration 동안 step(eased 0→1)을 매 프레임 호출. 마지막에 반드시 step(1).</summary>
        public static IEnumerator Run(float duration, Action<float> step, Func<float, float> ease = null)
        {
            ease ??= Ease.OutCubic;
            float t = 0f;
            while (t < duration)
            {
                step(ease(t / duration));
                yield return null;
                t += Time.deltaTime;
            }
            step(1f);
        }

        /// <summary>여러 코루틴을 동시에 돌리고 전부 끝날 때까지 기다린다.</summary>
        public static IEnumerator All(MonoBehaviour host, params IEnumerator[] routines)
        {
            var coroutines = new List<Coroutine>();
            foreach (var r in routines) coroutines.Add(host.StartCoroutine(r));
            foreach (var c in coroutines) yield return c;
        }
    }
}
