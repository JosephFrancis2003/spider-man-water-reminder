using System;
using System.Drawing;

internal sealed class Motion
{
    public const float AnchorX = 124f;
    public const float RestLength = 378f; // 10 cm at the Windows 96-DPI baseline
    public const float ArrivalSeconds = 1.18f;
    public const float HoldSeconds = 20f;
    public const float ReturnSeconds = 0.94f;
    public const float ArtWidth = 211f;
    public const float ArtHeight = ArtWidth * 410f / 320f;
    public const float GripY = ArtHeight * 87f / 410f;

    public float X { get; private set; }
    public float Y { get; private set; }
    public float Tilt { get; private set; }
    public float Bubble { get; private set; }
    public float Streaks { get; private set; }
    public bool Returning { get; private set; }
    public bool Finished { get; private set; }
    public bool Dragging { get; private set; }

    private readonly float maxY;
    private readonly float maxX;
    private float time;
    private float returnTime;
    private float returnX;
    private float returnY;
    private float returnTilt;
    private float returnBubble;
    private float springX;
    private float springY;
    private float velocityX;
    private float velocityY;
    private float targetX;
    private float targetY;
    private PointF dragPointer;
    private PointF dragOrigin;

    public Motion(float sceneWidth, float sceneHeight)
    {
        maxX = Math.Min(126f, Math.Max(30f, sceneWidth - 590f));
        maxY = Math.Max(RestLength, sceneHeight - (ArtHeight - GripY) - 15f);
        UpdatePose();
    }

    public void BeginDrag(PointF pointer)
    {
        if (Returning || time < 0.52f)
            return;

        Dragging = true;
        dragPointer = pointer;
        dragOrigin = new PointF(springX, springY);
        targetX = springX;
        targetY = springY;
    }

    public void MoveDrag(PointF pointer)
    {
        if (!Dragging)
            return;

        float x = dragOrigin.X + Resist(pointer.X - dragPointer.X, 0.006f);
        float y = dragOrigin.Y + Resist(pointer.Y - dragPointer.Y, 0.0042f);
        targetX = Math.Max(-17f, Math.Min(maxX, x));
        targetY = Math.Max(-145f, Math.Min(maxY - RestLength, y));
    }

    public void EndDrag()
    {
        Dragging = false;
        targetX = 0;
        targetY = 0;
    }

    public void Dismiss()
    {
        if (Returning)
            return;

        EndDrag();
        Returning = true;
        returnX = X;
        returnY = Y;
        returnTilt = Tilt;
        returnBubble = Bubble;
    }

    public void Step(float elapsed)
    {
        if (Finished)
            return;

        if (Returning)
        {
            returnTime += elapsed;
            Finished = returnTime >= ReturnSeconds;
        }
        else
        {
            time += elapsed;
            if (time >= ArrivalSeconds + HoldSeconds)
            {
                Dismiss();
                return;
            }

            float physicsTime = Math.Min(elapsed, 0.10f);
            while (physicsTime > 0)
            {
                float step = Math.Min(physicsTime, 1f / 120f);
                float stiffness = Dragging ? 470f : 208f;
                float damping = Dragging ? 36f : 15f;
                Integrate(ref springX, ref velocityX, targetX, stiffness, damping, step);
                Integrate(ref springY, ref velocityY, targetY, stiffness, damping, step);
                physicsTime -= step;
            }
        }

        UpdatePose();
    }

    private void UpdatePose()
    {
        if (Returning)
        {
            float preload = Unit(returnTime / 0.2f);
            float lift = Unit((returnTime - 0.2f) / (ReturnSeconds - 0.2f));
            float swing = (float)Math.Sin(lift * Math.PI);
            Y = Mix(returnY + 25f * Smooth(preload), -235f, (float)Math.Pow(lift, 1.8));
            X = Mix(returnX, AnchorX - 64f, lift) + 61f * swing;
            Tilt = Mix(returnTilt, -24f, lift) + 21f * swing;
            Bubble = returnBubble * (1f - Smooth(Unit(returnTime / 0.22f)));
            Streaks = Smooth(lift) * -1f;
            return;
        }

        float baseX;
        float baseY;
        float baseTilt;
        if (time < 0.60f)
        {
            float drop = time / 0.60f;
            float ease = drop * drop * (1.6f - 0.6f * drop);
            baseY = Mix(-235f, RestLength + 37f, ease);
            baseX = AnchorX + Mix(-24f, 21f, drop);
            baseTilt = Mix(-16f, 13f, drop);
            Streaks = Smooth(drop);
        }
        else
        {
            float settle = Unit((time - 0.60f) / (ArrivalSeconds - 0.60f));
            float oscillation = (float)(Math.Cos(settle * 8.8f) * Math.Pow(1f - settle, 2.25f));
            float afterArrival = Math.Max(0, time - ArrivalSeconds);
            float idle = Math.Min(1f, afterArrival * 1.5f);
            baseY = RestLength + 37f * oscillation + idle * (float)Math.Sin(afterArrival * 2.75f) * 1.6f;
            baseX = AnchorX + 21f * oscillation + idle * (float)Math.Sin(afterArrival * 2.15f) * 2.4f;
            baseTilt = 13f * oscillation + idle * (float)Math.Sin(afterArrival * 2.15f) * 1.65f;
            Streaks = 1f - Smooth(Unit(settle * 3.2f));
        }

        X = baseX + springX;
        Y = baseY + springY;
        Tilt = baseTilt - springX * 0.13f + Math.Max(-11f, Math.Min(11f, velocityX * 0.031f));
        Bubble = Unit((time - 0.73f) / (ArrivalSeconds - 0.73f));
    }

    private static void Integrate(ref float position, ref float velocity, float target, float stiffness, float damping, float step)
    {
        velocity += ((target - position) * stiffness - velocity * damping) * step;
        position += velocity * step;
    }

    private static float Resist(float value, float resistance)
    {
        return value / (1f + Math.Abs(value) * resistance);
    }

    internal static float Unit(float value)
    {
        return Math.Max(0f, Math.Min(1f, value));
    }

    internal static float Smooth(float value)
    {
        return value * value * (3f - 2f * value);
    }

    private static float Mix(float from, float to, float amount)
    {
        return from + (to - from) * amount;
    }
}
