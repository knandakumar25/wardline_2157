#nullable enable
using System;
using AxiomForce.Compat;
using UnityEngine;

namespace AxiomForce
{
    /// <summary>Side-view mission props with a destructible beacon and persistent collectible state.</summary>
    public sealed class PalaceObjective : MonoBehaviour, IDamageable
    {
        private string _kind = "Memory";

        /// <summary>
        /// What this prop is: "Memory", "Checkpoint", "Beacon", "Exit" and so on. Callers set it right after
        /// <c>AddComponent</c>, which is after <c>Awake</c> has already run, so setting "Beacon" here builds the
        /// beacon's hurtbox at that point. Without it the beacon was drawn but could never be hit.
        /// </summary>
        public string Kind
        {
            get => _kind;
            set
            {
                _kind = value;
                if (_built) EnsureHurtbox();
            }
        }

        public float CurrentHealth { get; private set; } = 210f;
        public bool Collected { get; private set; }
        public int ShieldCharges;
        public bool Shielded => ShieldCharges > 0;
        public bool Sealed;
        public bool Activated { get; private set; }

        /// <summary>Raised exactly once after beacon integrity reaches zero.</summary>
        public event Action? Neutralized;

        private AxArea2D? _hurtbox;
        private AxCanvasItem? _canvasItem;
        private Vector2 _position;
        private float _time;
        private bool _built;

        /// <summary>Position in game pixels.</summary>
        public Vector2 Position
        {
            get => _position;
            set => SetSpawnPosition(value);
        }

        private void Awake() => EnsureBuilt();

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            EnsureHurtbox();

            _canvasItem = GetComponent<AxCanvasItem>() ?? gameObject.AddComponent<AxCanvasItem>();
            _canvasItem.Draw = DrawCanvas;
            Redraw();
        }

        /// <summary>
        /// Gives a "Beacon" prop the area the player's attacks hit (collision layer 2, rectangle 76 x 108 px above the
        /// prop's base). The area sits on a child object, not on this one: the player's melee check takes the object that
        /// owns a hit area to be the area's parent and looks for <see cref="IDamageable"/> there, so an area on this
        /// same object would hit the container instead and the beacon would take no damage. The area stays at the
        /// child's origin and follows this object when <see cref="SetSpawnPosition"/> moves it. Does nothing for other
        /// kinds or when the area already exists, so it is safe to call from both <see cref="EnsureBuilt"/> and the
        /// <see cref="Kind"/> setter.
        /// </summary>
        private void EnsureHurtbox()
        {
            if (_kind != "Beacon" || _hurtbox != null) return;
            var hurtboxGo = new GameObject("Hurtbox");
            hurtboxGo.transform.SetParent(transform, false);
            _hurtbox = hurtboxGo.AddComponent<AxArea2D>();
            _hurtbox.Body.CollisionLayer = 2u;
            _hurtbox.Body.CollisionMask = 0u;
            var colGo = new GameObject("CollisionShape2D");
            colGo.transform.SetParent(hurtboxGo.transform, false);
            var shape = colGo.AddComponent<AxCollisionShape2D>();
            shape.Kind = AxShapeKind.Rectangle;
            shape.Position = new Vector2(0f, -48f);
            shape.Size = new Vector2(76f, 108f);
            _hurtbox.RebuildShapes();
        }

        public void SetSpawnPosition(Vector2 pos)
        {
            _position = pos;
            // The prop itself carries the position; a beacon's hurtbox child follows it.
            transform.localPosition = Phase11Helper.ToUnity(pos.x, pos.y);
        }

        private void Update()
        {
            _time += Time.deltaTime;
            Redraw();
        }

        /// <summary>Accepts real melee damage only while the demolition beacon is active.</summary>
        public void TakeDamage(float damage)
        {
            if (Kind != "Beacon" || Collected || damage <= 0f || Shielded) return;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - damage);
            if (CurrentHealth <= 0f)
            {
                SetCollected();
                if (_hurtbox != null) _hurtbox.Body.CollisionLayer = 0u;
                Neutralized?.Invoke();
            }
            Redraw();
        }

        /// <summary>Overloads one shield charge; returns true when the shield just dropped.</summary>
        public bool HitShield()
        {
            if (!Shielded) return false;
            ShieldCharges--;
            Redraw();
            return !Shielded;
        }

        /// <summary>Persists collection locally and hides the prop.</summary>
        public void SetCollected()
        {
            Collected = true;
            if (_hurtbox != null) _hurtbox.Body.CollisionLayer = 0u;
            Redraw();
        }

        /// <summary>Lights a Checkpoint shrine.</summary>
        public void Activate()
        {
            if (Kind != "Checkpoint" || Activated) return;
            Activated = true;
            Redraw();
        }

        public void Redraw() => _canvasItem?.QueueRedraw();

        private void DrawCanvas(AxCanvas _canvas)
        {
            if (Collected) return;

            CanvasColor cyan = Hex("#a8eae6");
            CanvasColor gold = Hex("#ebc290");
            if (Kind == "Checkpoint")
            {
                _canvas.DrawRect(-22f, -10f, 44f, 10f, Hex("#3b4152"));
                _canvas.DrawRect(-9f, -78f, 18f, 68f, Hex("#4a5063"));
                _canvas.DrawRect(-26f, -104f, 52f, 28f, Hex("#2b3040"));
                _canvas.DrawColoredPolygon(new[] { -38f, -104f, 0f, -132f, 38f, -104f }, Hex("#2f3446"));
                _canvas.DrawRect(-14f, -98f, 28f, 18f, Activated ? Hex("#ffcf8a") : Hex("#4b6a78"));
                if (Activated)
                {
                    float pulse = 1f + Mathf.Sin(_time * 3f) * 0.12f;
                    _canvas.DrawCircle(0f, -89f, 46f * pulse, Phase11Helper.ToCanvasColor(1f, 0.8f, 0.5f, 0.14f));
                    _canvas.DrawCircle(0f, -89f, 26f * pulse, Phase11Helper.ToCanvasColor(1f, 0.8f, 0.5f, 0.22f));
                }
            }
            else if (Kind == "Beacon")
            {
                _canvas.DrawColoredPolygon(new[] { -50f, 0f, -32f, -19f, -25f, -100f, 25f, -100f, 32f, -19f, 50f, 0f }, Hex("#17222f"));
                _canvas.DrawRect(-24f, -96f, 48f, 80f, Hex("#394257"));
                _canvas.DrawRect(-11f, -91f, 22f, 67f, Hex("#b5659c"));
                _canvas.DrawLine(0f, -88f, 0f, -27f, Hex("#f2adc7"), 5f, true);
                for (int i = 0; i < 3; i++)
                    _canvas.DrawArc(0f, -62f, 23f + i * 11f, Mathf.PI * 0.1f + _time, Mathf.PI * 1.8f + _time, 30, Phase11Helper.ToCanvasColor(0.74f, 0.44f, 0.88f, 0.65f), 2f, true);
                _canvas.DrawLine(-42f, 5f, -42f + 84f * CurrentHealth / 210f, 5f, Hex("#d58ec0"), 5f, true);
                if (Shielded)
                {
                    for (int c = 0; c < ShieldCharges; c++)
                        _canvas.DrawArc(0f, -56f, 74f + c * 9f + Mathf.Sin(_time * 3f + c) * 2f, 0f, Mathf.PI * 2f, 48, Phase11Helper.ToCanvasColor(0.55f, 0.9f, 1f, 0.8f - c * 0.15f), 3f, true);
                    _canvas.DrawCircle(0f, -56f, 70f, Phase11Helper.ToCanvasColor(0.5f, 0.85f, 1f, 0.12f));
                }
            }
            else if (Kind == "Blade")
            {
                _canvas.DrawRect(-48f, -18f, 96f, 18f, Hex("#1b2d38"));
                _canvas.DrawLine(-50f, -20f, 50f, -20f, gold, 4f, true);
                _canvas.DrawLine(-22f, -33f, 16f, -104f, cyan, 7f, true);
                _canvas.DrawLine(-32f, -48f, -2f, -34f, gold, 5f, true);
                _canvas.DrawArc(0f, -65f, 50f + Mathf.Sin(_time * 2f) * 3f, 0f, Mathf.PI * 2f, 36, cyan.WithAlpha(0.35f), 2f, true);
                if (Sealed)
                {
                    _canvas.DrawRect(-60f, -125f, 120f, 125f, Phase11Helper.ToCanvasColor(0.6f, 0.35f, 0.65f, 0.22f));
                    _canvas.DrawLine(-60f, -125f, 60f, 0f, Hex("#ffcf8a"), 4f, true);
                    _canvas.DrawLine(60f, -125f, -60f, 0f, Hex("#ffcf8a"), 4f, true);
                }
            }
            else if (Kind == "Exit")
            {
                _canvas.DrawRect(-58f, -174f, 12f, 174f, Hex("#8b4d4d"));
                _canvas.DrawRect(46f, -174f, 12f, 174f, Hex("#8b4d4d"));
                _canvas.DrawLine(-78f, -176f, 78f, -176f, gold, 12f, true);
                _canvas.DrawArc(0f, -82f, 64f, 0f, Mathf.PI * 2f, 48, Hex("#91e9d1"), 3f, true);
                _canvas.DrawLine(-28f, -82f, 27f, -82f, cyan, 3f, true);
                _canvas.DrawPolyline(new[] { 10f, -100f, 28f, -82f, 10f, -64f }, cyan, 3f, true);
            }
            else
            {
                float y = -32f + Mathf.Sin(_time * 2f) * 5f;
                _canvas.DrawColoredPolygon(new[] { 0f, y - 23f, 13f, y, 0f, y + 23f, -13f, y }, gold);
                _canvas.DrawArc(0f, y, 30f, 0f, Mathf.PI * 2f, 28, gold.WithAlpha(0.4f), 1.5f, true);
            }
        }

        private static CanvasColor Hex(string hex, float a = 1f) => Phase11Helper.Hex(hex, a);
    }
}
