using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Content.Menu
{
    public class Cinder
    {
        public int Time;
        public int Lifetime;
        public int IdentityIndex;
        public float Scale;
        public float Depth;
        public Color DrawColor;
        public Vector2 Velocity;
        public Vector2 Center;
        public Color TargetColor;
        public int ColorTransitionStartTime;

        public Cinder(int lifetime, int identity, float depth, Color color, Vector2 startingPosition, Vector2 startingVelocity)
        {
            Lifetime = lifetime;
            IdentityIndex = identity;
            Depth = depth;
            DrawColor = new Color(220, 180, 255, 220);
            Center = startingPosition;
            Velocity = startingVelocity;
            TargetColor = Color.White;
            ColorTransitionStartTime = (int)(lifetime * 0.4f);
            Scale = 1.5f;
        }

        public void Update()
        {
            Time++;
            Center += Velocity;

            if (Time < Lifetime * 0.5f)
            {
                Scale = MathHelper.Lerp(1.5f, 1f, (float)Time / (Lifetime * 0.5f));
            }

            if (Time >= ColorTransitionStartTime)
            {
                float progress = (float)(Time - ColorTransitionStartTime) / (Lifetime - ColorTransitionStartTime);
                DrawColor = Color.Lerp(DrawColor, TargetColor, progress * 0.2f);
            }

            if (Time > Lifetime * 0.8f)
            {
                DrawColor *= 0.95f;
            }
        }
    }

    public class SmokeParticle
    {
        public bool ShouldDestroy => Lifetime <= 0;
        public int Time;
        public int Lifetime;
        public float Scale;
        public Color DrawColor;
        public Vector2 Velocity;
        public Vector2 Center;

        public SmokeParticle(int lifetime, Color color, Vector2 startingPosition, Vector2 startingVelocity)
        {
            Lifetime = lifetime;
            DrawColor = color;
            Center = startingPosition;
            Velocity = startingVelocity;
            Scale = Main.rand.NextFloat(0.5f, 1.5f);
        }
    }
}