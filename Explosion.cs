using System;
using System.Collections.Generic;
using System.Numerics;
using Raylib_cs;

namespace Battleship;

/// A layered fireball + smoke + debris + shockwave burst, for when a ship sinks.
public class Explosion
{
    private class Particle
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Life;
        public float MaxLife;
        public float StartRadius;
        public float EndRadius;
        public Color StartColor;
        public Color EndColor;
    }

    private static readonly Random Rng = new();
    private readonly List<Particle> _particles = new();
    private readonly Vector2 _center;

    private float _flashLife;
    private readonly float _flashMaxLife;
    private readonly float _flashRadius;

    private float _shockLife;
    private readonly float _shockMaxLife;
    private readonly float _shockMaxRadius;

    public bool Done => _particles.Count == 0 && _flashLife <= 0 && _shockLife <= 0;

    /// `scale` sizes the whole burst down (radii, speeds, particle counts, and
    /// lifetime) for a quick per-cell hit instead of the full sunk-ship blast.
    public Explosion(Vector2 pos, Color tint, float scale = 1f)
    {
        _center = pos;

        _flashMaxLife = _flashLife = 0.15f * scale;
        _flashRadius = 60f * scale;

        _shockMaxLife = _shockLife = 0.65f * scale;
        _shockMaxRadius = 130f * scale;

        // Fireball: white-hot core cooling through yellow/orange into dark smoke.
        int fireballCount = Math.Max(6, (int)(70 * scale));
        for (int i = 0; i < fireballCount; i++)
        {
            float angle = (float)(Rng.NextDouble() * Math.PI * 2);
            float speed = (160f + (float)Rng.NextDouble() * 300f) * scale;
            var vel = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed;
            float life = (0.55f + (float)Rng.NextDouble() * 0.6f) * scale;
            var startColor = Rng.NextDouble() < 0.5
                ? new Color(255, 250, 210, 255)
                : new Color(255, 160, 50, 255);
            _particles.Add(new Particle
            {
                Pos = pos, Vel = vel, Life = life, MaxLife = life,
                StartRadius = (4f + (float)Rng.NextDouble() * 6f) * scale,
                EndRadius = 1f * scale,
                StartColor = startColor,
                EndColor = new Color(90, 40, 20, 0),
            });
        }

        // Smoke: slower, bigger, darker, lingers and drifts upward.
        int smokeCount = Math.Max(2, (int)(28 * scale));
        for (int i = 0; i < smokeCount; i++)
        {
            float angle = (float)(Rng.NextDouble() * Math.PI * 2);
            float speed = (25f + (float)Rng.NextDouble() * 70f) * scale;
            var vel = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed - new Vector2(0, 35f * scale);
            float life = (1.0f + (float)Rng.NextDouble() * 0.7f) * scale;
            _particles.Add(new Particle
            {
                Pos = pos, Vel = vel, Life = life, MaxLife = life,
                StartRadius = (7f + (float)Rng.NextDouble() * 7f) * scale,
                EndRadius = (18f + (float)Rng.NextDouble() * 12f) * scale,
                StartColor = new Color(70, 68, 66, 210),
                EndColor = new Color(35, 34, 32, 0),
            });
        }

        // Debris chips tinted toward the ship's own color.
        int debrisCount = Math.Max(4, (int)(20 * scale));
        for (int i = 0; i < debrisCount; i++)
        {
            float angle = (float)(Rng.NextDouble() * Math.PI * 2);
            float speed = (220f + (float)Rng.NextDouble() * 300f) * scale;
            var vel = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed;
            float life = (0.4f + (float)Rng.NextDouble() * 0.4f) * scale;
            _particles.Add(new Particle
            {
                Pos = pos, Vel = vel, Life = life, MaxLife = life,
                StartRadius = (2f + (float)Rng.NextDouble() * 2.5f) * scale,
                EndRadius = 0.5f * scale,
                StartColor = tint,
                EndColor = new Color((int)tint.R, (int)tint.G, (int)tint.B, 0),
            });
        }
    }

    public void Update(float dt)
    {
        if (_flashLife > 0) _flashLife -= dt;
        if (_shockLife > 0) _shockLife -= dt;

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Pos += p.Vel * dt;
            p.Vel *= 0.92f;
            p.Life -= dt;
            if (p.Life <= 0) _particles.RemoveAt(i);
        }
    }

    private static Color LerpColor(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new Color(
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t),
            (int)(a.A + (b.A - a.A) * t));
    }

    public void Draw()
    {
        if (_shockLife > 0)
        {
            float t = 1f - _shockLife / _shockMaxLife;
            float radius = _shockMaxRadius * t;
            int alpha = (int)(220 * (1f - t));
            Raylib.DrawCircleLinesV(_center, radius, new Color(255, 230, 160, alpha));
            Raylib.DrawCircleLinesV(_center, radius * 0.9f, new Color(255, 230, 160, alpha / 2));
        }

        foreach (var p in _particles)
        {
            float t = 1f - p.Life / p.MaxLife;
            float radius = p.StartRadius + (p.EndRadius - p.StartRadius) * t;
            var color = LerpColor(p.StartColor, p.EndColor, t);
            if (radius > 0.3f)
                Raylib.DrawCircleV(p.Pos, radius, color);
        }

        if (_flashLife > 0)
        {
            float t = _flashLife / _flashMaxLife;
            Raylib.DrawCircleV(_center, _flashRadius * t, new Color(255, 255, 240, (int)(255 * t)));
        }
    }
}
