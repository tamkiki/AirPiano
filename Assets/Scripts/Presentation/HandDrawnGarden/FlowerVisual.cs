using UnityEngine;
using UnityEngine.UI;

namespace DesertBloom
{
    public enum FlowerVisualPart
    {
        Background,
        Flower
    }

    [ExecuteAlways]
    public sealed class FlowerVisual : Image
    {
        public HandDrawnGardenView Controller;
        public FlowerVisualPart Part;

        [Range(0, 6)]
        public int Note;

        [HideInInspector]
        public Vector2 ReferenceOrigin;

        [Header("Custom sprite animation")]
        [Range(0, 1)]
        public float BloomGrowth = .12f;

        [Header("Authored artwork")]
        [HideInInspector] public bool AuthoredSpriteArt;
        public Vector2 BloomCenterOffset;
        [Range(0,1)] public float FeedbackTintStrength=.35f;
        public Vector3 BloomWorldPosition=>rectTransform.TransformPoint(BloomCenterOffset);

        [Header("Flower feedback colors")]
        public Color TargetColor = new Color(242/255f,198/255f,109/255f,1);
        public Color CorrectColor = new Color(141/255f,189/255f,157/255f,1);
        public Color WrongColor = new Color(228/255f,154/255f,159/255f,1);

        Vector3 restScale;
        Vector2 restPosition;
        Color restColor;
        bool feedbackApplied;

        protected override void OnEnable()
        {
            base.OnEnable();

            restScale = transform.localScale;
            restPosition = rectTransform.anchoredPosition;
            restColor = color;
            feedbackApplied = false;
            raycastTarget = false;
        }

        void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                RestoreAppearance();
                return;
            }

            if (Controller == null ||
                Controller.App == null ||
                sprite == null)
            {
                return;
            }

            var app = Controller.App;

            if (Part == FlowerVisualPart.Flower &&
                Note >= 0 &&
                Note < 7)
            {
                // Capture the authored appearance before applying feedback.
                if (!feedbackApplied)
                {
                    restScale = transform.localScale;
                    restPosition = rectTransform.anchoredPosition;
                    restColor = color;
                    feedbackApplied = true;
                }

                transform.localScale =
                    restScale * (1f + app.Glow[Note] * BloomGrowth);

                Color feedbackColor = restColor;

                if (app.UI != null)
                {
                    switch (app.UI.KeyState(Note))
                    {
                        case BloomKeyState.Target:
                            feedbackColor = TargetColor;
                            break;

                        case BloomKeyState.Correct:
                        case BloomKeyState.Played:
                            feedbackColor = CorrectColor;
                            break;

                        case BloomKeyState.Wrong:
                        case BloomKeyState.Miss:
                            feedbackColor = WrongColor;
                            break;
                    }
                }

                feedbackColor.a = restColor.a;
                if(AuthoredSpriteArt)feedbackColor=Color.Lerp(restColor,feedbackColor,FeedbackTintStrength);
                // A quick attack keeps feedback clear; a gentler release avoids flashing.
                float rate = feedbackColor == restColor ? 12f : 30f;
                color = Color.Lerp(color, feedbackColor,
                    1f - Mathf.Exp(-rate * Time.unscaledDeltaTime));
            }


        }

        void RestoreAppearance()
        {
            if (!feedbackApplied)
            {
                return;
            }

            transform.localScale = restScale;
            rectTransform.anchoredPosition = restPosition;
            color = restColor;
            feedbackApplied = false;
        }

        protected override void OnDisable()
        {
            RestoreAppearance();
            base.OnDisable();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            if (sprite != null)
            {
                base.OnPopulateMesh(vh);
                return;
            }

            vh.Clear();

        }
    }
}
