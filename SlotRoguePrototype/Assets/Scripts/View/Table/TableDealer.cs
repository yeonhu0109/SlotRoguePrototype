using System;
using System.Collections;
using UnityEngine;

namespace SlotRogue.View
{
    /// <summary>
    /// 딜러(적) 한 명: DealerAnchor에 선 2D 픽셀 빌보드 (30×39 스프라이트, 높이 약 1.6m, 세로축만 카메라를 향함).
    /// 스프라이트 아래쪽은 테이블 면보다 낮게 두어 하반신이 테이블 뒤에 가려진다 (Sprites/Default = Unlit, 깊이 테스트).
    /// 연출 코루틴은 파라미터만 트윈하고, 실제 위치·색·프레임은 LateUpdate에서 계산한다.
    /// </summary>
    public sealed class TableDealer : MonoBehaviour
    {
        public enum Kind { Drunk, Counter, Abyss }

        /// <summary>스프라이트 전체 높이(m)와 바닥 높이(테이블 면 y=0 기준). 아래 약 0.3m는 테이블 뒤로 숨는다.</summary>
        const float Height = 1.6f, Bottom = -0.3f;
        /// <summary>Sink=1일 때 내려가는 거리 (머리까지 테이블 뒤로 숨음).</summary>
        const float SinkDepth = 1.5f;

        public Kind Type { get; private set; }

        // ── 연출 파라미터 ──
        public float Presence, Sink, Lunge, Shake, Flash, BlockLevel, ShieldFlash, Burn, EyeBoost;

        SceneRig sceneRig;
        Transform body;
        SpriteRenderer sprite, barrier, flame;
        SpriteRenderer[] eyes = Array.Empty<SpriteRenderer>();
        Sprite[] frames;
        Color tint;
        float talkUntil, seed;
        Coroutine motion;

        // 스프라이트 로컬 좌표(1단위 = 1/PixelPPU) ← 스프라이트 픽셀 (중앙 피벗)
        static Vector3 SpritePx(float x, float y) =>
            new Vector3((x - PixelArt.DealerWidth * 0.5f) / SceneRig.PixelPPU, (y - PixelArt.DealerHeight * 0.5f) / SceneRig.PixelPPU, 0f);

        // ───────────── 생성 ─────────────

        public static TableDealer Create(SceneRig sceneRig, int floor)
        {
            var go = new GameObject("Dealer");
            go.transform.SetParent(sceneRig.DealerAnchor, false);
            var d = go.AddComponent<TableDealer>();
            d.sceneRig = sceneRig;
            d.Type = floor <= 0 ? Kind.Drunk : floor == 1 ? Kind.Counter : Kind.Abyss;
            d.seed = UnityEngine.Random.value * 10f;
            d.Build();
            d.Presence = 0f;
            d.Sink = 1f;
            d.LateUpdate();
            return d;
        }

        void Build()
        {
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);

            frames = new Sprite[PixelArt.DealerFrameCount];
            for (int i = 0; i < frames.Length; i++) frames[i] = PixelArt.DealerFrame(i) ?? TableArt.DealerFallback;

            // 스프라이트 크기: 39픽셀 = Height m
            float unit = Height / (PixelArt.DealerHeight / SceneRig.PixelPPU);
            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(body, false);
            spriteGo.transform.localPosition = new Vector3(0f, Bottom + Height * 0.5f, 0f);
            spriteGo.transform.localScale = Vector3.one * unit;
            sprite = spriteGo.AddComponent<SpriteRenderer>();
            sprite.sprite = frames[0];
            sprite.sortingOrder = 10;

            barrier = Part("Barrier", TableArt.Barrier, SpritePx(15f, 21.5f), 9);

            switch (Type)
            {
                case Kind.Drunk: tint = new Color(1f, 0.78f, 0.66f); break;     // 술에 전 붉은 얼굴 (따뜻한 스포트)
                case Kind.Counter: tint = new Color(0.66f, 0.8f, 1f); break;    // 차가운 청색
                default:
                    tint = new Color(0.32f, 0.26f, 0.32f);                      // 어둠에 잠긴 실루엣
                    // 붉게 빛나는 눈 (원래 눈 픽셀 위에 덮는다)
                    eyes = new[] { Part("Eye", TableArt.Pixel, SpritePx(12.5f, 33.5f), 11), Part("Eye", TableArt.Pixel, SpritePx(16.5f, 33.5f), 11) };
                    break;
            }

            flame = Part("Burn", TableArt.Burn, SpritePx(3f, 15f), 12);   // 왼손 위

            // 다른 모듈이 읽는 지점: 의도 아이콘(머리 위 약간 오른쪽), 피해 숫자(가슴)
            var intent = new GameObject("IntentAnchor").transform;
            intent.SetParent(body, false);
            intent.localPosition = new Vector3(0.6f, Bottom + Height + 0.15f, 0f);
            var hit = new GameObject("HitAnchor").transform;
            hit.SetParent(body, false);
            hit.localPosition = new Vector3(0f, Bottom + Height * 0.55f, -0.05f);
            sceneRig.Follow(sceneRig.DealerIntent, intent);
            sceneRig.Follow(sceneRig.DealerHit, hit);
        }

        SpriteRenderer Part(string name, Sprite s, Vector3 local, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(sprite.transform, false);
            go.transform.localPosition = local;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = s;
            r.sortingOrder = order;
            return r;
        }

        // ───────────── 매 프레임 합성 ─────────────

        void Update()
        {
            Flash = Mathf.MoveTowards(Flash, 0f, Time.deltaTime * 4f);
            ShieldFlash = Mathf.MoveTowards(ShieldFlash, 0f, Time.deltaTime * 3f);
            Shake = Mathf.MoveTowards(Shake, 0f, Time.deltaTime * 3f);
            EyeBoost = Mathf.MoveTowards(EyeBoost, 0f, Time.deltaTime * 1.5f);
        }

        void LateUpdate()
        {
            if (body == null) return;

            // 세로축 빌보드: 카메라 쪽을 본다 (스프라이트 앞면 = 카메라가 +z로 바라볼 때)
            var cam = sceneRig.Camera.transform.position;
            var dir = transform.position - cam;
            dir.y = 0f;
            if (dir.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

            float t = Time.time + seed;
            float presence = Mathf.Clamp01(Presence);

            // 숨쉬기 (술꾼은 크게 휘청, 카운터는 거의 정지, 심연은 느리게 떠오름). 단위 m.
            float bob = Type == Kind.Drunk ? Mathf.Sin(t * 1.6f) * 0.05f : Type == Kind.Counter ? Mathf.Sin(t * 2.2f) * 0.02f : Mathf.Sin(t * 0.9f) * 0.04f;
            float sway = Type == Kind.Drunk ? Mathf.Sin(t * 0.8f) * 0.05f : 0f;
            float shakeX = Shake > 0f ? Mathf.Sin(t * 70f) * Shake * 0.06f : 0f;
            // Lunge > 0: 카메라 쪽(-z)으로 덮쳐 오며 살짝 숙인다. < 0: 몸을 젖힌다.
            body.localPosition = new Vector3(sway + shakeX, bob - Sink * SinkDepth - Mathf.Max(0f, Lunge) * 0.12f, -Lunge * 0.45f);

            // 말하기 프레임
            int frame = Time.time < talkUntil ? 1 + (int)(Time.time * 10f) % 3 : 0;
            sprite.sprite = frames[frame];

            // 색: 어둠에서 떠오름 → 층별 색조, 피격 시 붉게 + 깜빡임
            var c = Color.Lerp(Color.black, tint, presence);
            if (Flash > 0f) c = Color.Lerp(c, new Color(1f, 0.25f, 0.2f), Flash);
            c.a = Mathf.Clamp01(presence * 3f);
            sprite.color = c;
            sprite.enabled = !(Flash > 0.45f && (int)(Time.time * 24f) % 2 == 0);

            float eyeA = presence * Mathf.Clamp01(0.75f + 0.25f * Mathf.Sin(t * 3f) + EyeBoost);
            foreach (var e in eyes) e.color = new Color(1f, 0.1f + EyeBoost * 0.4f, 0.1f, eyeA);

            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 5f);
            barrier.color = new Color(1f, 1f, 1f, Mathf.Clamp01(BlockLevel * 0.7f * pulse + ShieldFlash) * presence);
            flame.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Burn));
            flame.transform.localPosition = SpritePx(3f, 15f + Burn * 6f);
        }

        // ───────────── 연출 (Sequencer용) ─────────────

        public void Talk(float seconds) => talkUntil = Mathf.Max(talkUntil, Time.time + seconds);

        /// <summary>등장: 테이블 뒤에서 솟아오르며 어둠 속에서 밝아지고 눈이 번쩍.</summary>
        public IEnumerator Enter()
        {
            gameObject.SetActive(true);
            yield return Tween.Run(0.85f, k =>
            {
                Sink = 1f - k;
                Presence = Mathf.Clamp01(k * 1.3f - 0.15f);
            }, Ease.OutCubic);
            EyeBoost = 1.2f;
            Talk(0.6f);
        }

        /// <summary>공격: 몸을 살짝 젖혔다가 카메라 쪽으로 덮친다. 충격 시점에 onImpact.</summary>
        public IEnumerator Attack(Action onImpact)
        {
            Stop();
            Talk(0.7f);
            yield return Tween.Run(0.16f, k => Lunge = -0.5f * k, Ease.OutQuad);
            yield return Tween.Run(0.09f, k => Lunge = Mathf.Lerp(-0.5f, 1f, k), Ease.InQuad);
            Shake = 0.4f;
            onImpact?.Invoke();
            Play(Tween.Run(0.3f, k => Lunge = 1f - k, Ease.InOutQuad));
            yield return new WaitForSeconds(0.12f);
        }

        /// <summary>공격 아닌 행동(방어/판돈): 말하며 고개를 까딱.</summary>
        public IEnumerator Gesture(bool block, bool stake)
        {
            Stop();
            Talk(0.6f);
            if (block) ShieldFlash = 0.8f;
            yield return Tween.Run(0.12f, k => Lunge = -0.25f * k, Ease.OutQuad);
            yield return Tween.Run(0.2f, k => Lunge = -0.25f * (1f - k), Ease.InOutQuad);
        }

        /// <summary>피격: 붉은 번쩍임 + 흔들림 (막혔으면 방어막만 번쩍).</summary>
        public void Flinch(int amount, int absorbed)
        {
            if (absorbed > 0) ShieldFlash = 1f;
            if (amount <= 0) return;
            Flash = 1f;
            Shake = Mathf.Clamp(0.5f + amount * 0.05f, 0.5f, 1.2f);
            Play(Tween.Run(0.08f, k => Lunge = -0.3f * k), Tween.Run(0.25f, k => Lunge = -0.3f * (1f - k), Ease.InOutQuad));
        }

        public void Startle()
        {
            EyeBoost = 1f;
            Shake = 0.35f;
            Talk(0.4f);
        }

        public void Chuckle() => Play(LaughMotion(0.5f));

        public IEnumerator Laugh(float duration)
        {
            Play(LaughMotion(duration));
            yield return new WaitForSeconds(duration);
        }

        IEnumerator LaughMotion(float duration)
        {
            Talk(duration);
            yield return Tween.Run(duration, k => Lunge = -Mathf.Abs(Mathf.Sin(k * Mathf.PI * 4f)) * 0.25f, Ease.Linear);
            Lunge = 0f;
        }

        public void SetBlockLevel(float target)
        {
            if (!isActiveAndEnabled) { BlockLevel = target; return; }
            float from = BlockLevel;
            StartCoroutine(Tween.Run(0.25f, k => BlockLevel = Mathf.Lerp(from, target, k)));
        }

        public IEnumerator RaiseBlock()
        {
            ShieldFlash = 1f;
            float from = BlockLevel;
            yield return Tween.Run(0.18f, k => BlockLevel = Mathf.Lerp(from, 1f, k), Ease.OutQuad);
        }

        /// <summary>카드 태우기: 왼손 위로 불꽃이 솟았다 꺼진다.</summary>
        public IEnumerator BurnCard()
        {
            Talk(0.4f);
            float from = Burn;
            yield return Tween.Run(0.12f, k => Burn = Mathf.Lerp(from, 1f, k), Ease.OutBack);
            yield return new WaitForSeconds(0.15f);
            yield return Tween.Run(0.25f, k => Burn = 1f - k, Ease.InOutQuad);
        }

        /// <summary>판돈 밀기 전 몸을 앞으로 기울임 (TableView.PushChips).</summary>
        public void LeanIn() { Stop(); Talk(0.5f); Play(Tween.Run(0.15f, k => Lunge = 0.35f * k, Ease.OutQuad)); }

        public void Relax() { float from = Lunge; Play(Tween.Run(0.3f, k => Lunge = from * (1f - k), Ease.InOutQuad)); }

        /// <summary>쓰러짐: 번쩍이며 흔들리다 테이블 뒤로 가라앉고 어둠에 사라진다.</summary>
        public IEnumerator Collapse()
        {
            Stop();
            Flash = 1f;
            Shake = 1.2f;
            EyeBoost = 1.5f;
            Talk(0.3f);
            float block0 = BlockLevel;
            yield return Tween.Run(0.25f, k => { BlockLevel = Mathf.Lerp(block0, 0f, k); Lunge = -0.4f * k; }, Ease.OutQuad);
            yield return Tween.Run(0.6f, k =>
            {
                Lunge = Mathf.Lerp(-0.4f, 0f, k);
                Sink = k;
                Presence = 1f - k;
            }, Ease.InQuad);
            gameObject.SetActive(false);
        }

        // ───────────── 내부 ─────────────

        void Stop()
        {
            if (motion != null) StopCoroutine(motion);
            motion = null;
        }

        void Play(params IEnumerator[] steps)
        {
            Stop();
            if (isActiveAndEnabled) motion = StartCoroutine(Chain(steps));
        }

        static IEnumerator Chain(IEnumerator[] steps)
        {
            foreach (var s in steps) yield return s;
        }
    }
}
