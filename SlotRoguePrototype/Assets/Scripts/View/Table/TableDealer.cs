using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace SlotRogue.View
{
    /// <summary>
    /// 딜러(적) 한 명. 픽셀 스프라이트(30×39) × 2배, DealerArea 중앙 기준.
    /// 하반신은 RectMask2D로 테이블 윗변(y=612) 아래를 잘라 레일 뒤에 숨긴다.
    /// 연출 코루틴은 파라미터만 트윈하고, 실제 위치·색·프레임은 LateUpdate에서 6단위로 맞춰 계산한다.
    /// </summary>
    public sealed class TableDealer : MonoBehaviour
    {
        public enum Kind { Drunk, Counter, Abyss }

        public const int Scale = 2;
        const int Px = SceneRig.PixelScale * Scale;   // 스프라이트 1픽셀 = 캔버스 12
        /// <summary>DealerArea 중앙 기준, 테이블 윗변 (캔버스 y=612).</summary>
        const float RailY = -42f;
        /// <summary>의도 아이콘 / 피해 숫자 기준점 (DealerArea 로컬, 연출 오프셋은 매 프레임 더한다).</summary>
        static readonly Vector2 IntentBase = new Vector2(276f, 150f), HitBase = new Vector2(0f, 36f);

        public Kind Type { get; private set; }

        // ── 연출 파라미터 ──
        public float Presence, Sink, Lunge, Shake, Flash, BlockLevel, ShieldFlash, Burn, EyeBoost;

        RectTransform area, rig, intentAnchor, hitAnchor;
        Image body, barrier, flame;
        Image[] eyes = Array.Empty<Image>();
        Sprite[] frames;
        Color tint;
        float talkUntil, seed;
        Coroutine motion;

        // ───────────── 생성 ─────────────

        public static TableDealer Create(SceneRig sceneRig, int floor)
        {
            var area = sceneRig.DealerArea;
            // 테이블 윗변 아래를 잘라내는 클립 영역 (위로는 넉넉히)
            var clip = UIFactory.Rect(area, "Dealer");
            UIFactory.Place(clip, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0f, RailY), new Vector2(600f, 420f));
            clip.gameObject.AddComponent<RectMask2D>();

            var d = clip.gameObject.AddComponent<TableDealer>();
            d.Type = floor <= 0 ? Kind.Drunk : floor == 1 ? Kind.Counter : Kind.Abyss;
            d.area = area;
            d.intentAnchor = sceneRig.DealerIntent;
            d.hitAnchor = sceneRig.DealerHit;
            d.seed = UnityEngine.Random.value * 10f;
            d.Build(clip);
            d.Presence = 0f;
            d.Sink = 1f;
            d.LateUpdate();
            return d;
        }

        void Build(RectTransform clip)
        {
            // rig 원점 = DealerArea 중앙
            rig = UIFactory.Rect(clip, "Rig");
            UIFactory.Place(rig, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, -RailY), Vector2.zero);

            barrier = UIFactory.PixelImage(rig, "Barrier", TableArt.Barrier, Scale);
            barrier.rectTransform.anchoredPosition = new Vector2(0f, 24f);

            frames = new Sprite[PixelArt.DealerFrameCount];
            for (int i = 0; i < frames.Length; i++) frames[i] = PixelArt.DealerFrame(i) ?? TableArt.DealerFallback;
            body = UIFactory.PixelImage(rig, "Body", frames[0], Scale);

            switch (Type)
            {
                case Kind.Drunk: tint = new Color(1f, 0.74f, 0.64f); break;     // 술에 전 붉은 얼굴
                case Kind.Counter: tint = new Color(0.62f, 0.78f, 1f); break;   // 차가운 청색
                default:
                    tint = new Color(0.3f, 0.24f, 0.3f);                        // 어둠에 잠긴 실루엣
                    // 붉게 빛나는 눈 (원래 눈 픽셀 위에 덮는다)
                    eyes = new[] { Eye(-30f), Eye(18f) };
                    break;
            }

            flame = UIFactory.PixelImage(rig, "Burn", TableArt.Burn, Scale);
            flame.rectTransform.anchoredPosition = new Vector2(-144f, -48f);   // 왼손 위
        }

        Image Eye(float x)
        {
            var img = UIFactory.PixelImage(body.rectTransform, "Eye", TableArt.Pixel, Scale, new Color(1f, 0.1f, 0.1f));
            img.rectTransform.anchoredPosition = new Vector2(x, 168f);
            return img;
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
            if (rig == null) return;
            float t = Time.time + seed;
            float presence = Mathf.Clamp01(Presence);

            // 숨쉬기 (술꾼은 크게 휘청, 카운터는 거의 정지, 심연은 느리게 떠오름)
            float bob = Type == Kind.Drunk ? Mathf.Sin(t * 1.6f) * 1.4f : Type == Kind.Counter ? Mathf.Sin(t * 2.2f) * 0.6f : Mathf.Sin(t * 0.9f) * 1.0f;
            float sway = Type == Kind.Drunk ? Mathf.Sin(t * 0.8f) * 1.2f : 0f;
            float shakeX = Shake > 0f ? Mathf.Sin(t * 70f) * Shake * 2.5f : 0f;
            var offset = new Vector2(Snap((sway + shakeX) * 6f), Snap(bob * 6f - Sink * 420f - Lunge * 48f));
            rig.anchoredPosition = new Vector2(0f, -RailY) + offset;

            // 말하기 프레임
            int frame = Time.time < talkUntil ? 1 + (int)(Time.time * 10f) % 3 : 0;
            body.sprite = frames[frame];

            // 색: 어둠에서 떠오름 → 층별 색조, 피격 시 붉게 + 깜빡임
            var c = Color.Lerp(Color.black, tint, presence);
            if (Flash > 0f) c = Color.Lerp(c, new Color(1f, 0.25f, 0.2f), Flash);
            c.a = Mathf.Clamp01(presence * 3f);
            body.color = c;
            body.enabled = !(Flash > 0.45f && (int)(Time.time * 24f) % 2 == 0);

            float eyeA = presence * Mathf.Clamp01(0.75f + 0.25f * Mathf.Sin(t * 3f) + EyeBoost);
            foreach (var e in eyes) e.color = new Color(1f, 0.1f + EyeBoost * 0.4f, 0.1f, eyeA);

            float pulse = 0.85f + 0.15f * Mathf.Sin(t * 5f);
            barrier.color = new Color(1f, 1f, 1f, Mathf.Clamp01(BlockLevel * 0.7f * pulse + ShieldFlash) * presence);
            flame.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Burn));
            flame.rectTransform.anchoredPosition = new Vector2(-144f, Snap(-48f + Burn * 36f));

            // 다른 모듈이 읽는 지점
            if (intentAnchor != null) intentAnchor.anchoredPosition = IntentBase + offset;
            if (hitAnchor != null) hitAnchor.anchoredPosition = HitBase + offset;
        }

        static float Snap(float v) => Mathf.Round(v / SceneRig.PixelScale) * SceneRig.PixelScale;

        // ───────────── 연출 (Sequencer용) ─────────────

        public void Talk(float seconds) => talkUntil = Mathf.Max(talkUntil, Time.time + seconds);

        /// <summary>등장: 레일 뒤에서 솟아오르며 어둠 속에서 밝아지고 눈이 번쩍.</summary>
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

        /// <summary>공격: 몸을 살짝 젖혔다가 앞으로 내리꽂는다. 충격 시점에 onImpact.</summary>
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

        /// <summary>쓰러짐: 번쩍이며 흔들리다 레일 뒤로 가라앉고 어둠에 사라진다.</summary>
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
