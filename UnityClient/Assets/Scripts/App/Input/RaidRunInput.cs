namespace DnfRaidDemo
{
    // Sample once per rendered frame, before fixed ticks. Run is a held network state so a
    // lost/reordered movement packet cannot lose the second tap or fabricate another tap.
    public sealed class RaidRunInput
    {
        public const float DoubleTapWindow = .25f;
        int lastTapDirection, runDirection, previousHeldDirection;
        float lastTapAt = float.NegativeInfinity;

        public bool Running
        {
            get
            {
                return runDirection != 0;
            }
        }

        public void Reset()
        {
            lastTapDirection = runDirection = previousHeldDirection = 0;
            lastTapAt = float.NegativeInfinity;
        }

        public void SampleKeys(bool leftHeld, bool rightHeld, bool leftPressed, bool rightPressed, float now)
        {
            // Opposite keys held together are an ambiguous chord, never a second forward tap.
            if (leftHeld && rightHeld)
            {
                Reset();
                return;
            }

            Sample((rightHeld ? 1 : 0) - (leftHeld ? 1 : 0),
                (rightPressed ? 1 : 0) - (leftPressed ? 1 : 0), now);
        }

        public void Sample(int heldDirection, int pressedDirection, float now)
        {
            if (float.IsNaN(now) || float.IsInfinity(now) || heldDirection < -1 || heldDirection > 1 ||
                pressedDirection < -1 || pressedDirection > 1)
            {
                Reset();
                return;
            }

            if (now < lastTapAt)
            {
                Reset();
            }

            int previousHeld = previousHeldDirection;
            previousHeldDirection = heldDirection;

            if (heldDirection == 0 || heldDirection != runDirection)
            {
                runDirection = 0;
            }

            if (pressedDirection == 0 || pressedDirection == previousHeld)
            {
                return;
            }

            if (heldDirection != pressedDirection)
            {
                lastTapDirection = 0;
                return;
            }

            if (heldDirection == pressedDirection && lastTapDirection == pressedDirection
                && now >= lastTapAt && now - lastTapAt <= DoubleTapWindow)
            {
                runDirection = pressedDirection;
            }

            lastTapDirection = pressedDirection;
            lastTapAt = now;
        }
    }
}
