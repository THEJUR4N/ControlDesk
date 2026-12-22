using System;

internal enum PollTransition { None, Started, Adjusted, Restored, Calibrated, Lost, StillSlow, FastProbe, ProbeFailed }

internal sealed class PollRecovery
{
    private bool connected, recovering, changedPace, preciseForJitter, attemptedPrecision, notifiedSlow, probing;
    private int tier, apiSpikes, jitterSpikes, good, absent;
    private double lastApi = -9999, lastJitter = -9999, lastFault, started, stableSince, nextProbe;
    private double goodSince, worstJitter;
    public bool Recovering { get { return recovering; } }
    public bool PreciseForJitter { get { return preciseForJitter; } }
    public int GoodReads { get { return good; } }
    public double GoodSince { get { return goodSince; } }
    public double WorstJitter { get { return worstJitter; } }

    public PollTransition Record(double now, double apiMs, bool available, double jitter, bool clockCanImprove, bool preciseUsed)
    {
        bool previouslyConnected = connected;
        connected = available;
        absent = available ? 0 : Math.Min(6, absent + 1);
        if (!available)
        {
            bool lost = recovering;
            recovering = changedPace = preciseForJitter = attemptedPrecision = notifiedSlow = probing = false;
            tier = apiSpikes = jitterSpikes = good = 0;
            stableSince = nextProbe = 0;
            lastApi = lastJitter = -9999;
            return lost ? PollTransition.Lost : PollTransition.None;
        }
        if (previouslyConnected && preciseForJitter && !preciseUsed && !clockCanImprove)
        {
            // A native timer failure must not turn into a successful timer calibration.
            preciseForJitter = false;
            if (tier == 0) changedPace = false;
        }

        bool slow = apiMs >= 20, late = previouslyConnected && jitter >= 15;
        if (slow || late)
        {
            stableSince = 0;
            bool start = !recovering;
            recovering = true;
            if (start) { started = now; notifiedSlow = false; attemptedPrecision = false; }
            good = 0;
            lastFault = now;
            if (probing)
            {
                tier = Math.Max(1, tier);
                probing = false;
                changedPace = true;
                nextProbe = now + 8000;
                return PollTransition.ProbeFailed;
            }
            if (late) { jitterSpikes = now - lastJitter <= 500 ? jitterSpikes + 1 : 1; lastJitter = now; }
            if (slow) { apiSpikes = now - lastApi <= 500 ? apiSpikes + 1 : 1; lastApi = now; }
            if (late && jitterSpikes >= 2 && clockCanImprove && !preciseUsed && !attemptedPrecision)
            {
                preciseForJitter = attemptedPrecision = changedPace = true;
                return PollTransition.Adjusted;
            }
            int targetTier = apiSpikes >= 6 && slow ? 3 : apiSpikes >= 4 && slow ? 2 : apiSpikes >= 2 && slow ? 1 : 0;
            if (targetTier > tier)
            {
                tier = targetTier;
                changedPace = true;
                return PollTransition.Adjusted;
            }
            if (!notifiedSlow && now-started >= 800)
            {
                notifiedSlow = true;
                return PollTransition.StillSlow;
            }
            return start ? PollTransition.Started : PollTransition.None;
        }

        if (apiMs > 12 || jitter > 12)
        {
            good = 0;
            stableSince = 0;
            if (recovering && !notifiedSlow && now-started >= 800)
            {
                notifiedSlow = true;
                return PollTransition.StillSlow;
            }
            return PollTransition.None;
        }

        if (stableSince == 0) stableSince = now;
        if (recovering)
        {
            if (good == 0) { goodSince = now; worstJitter = 0; }
            worstJitter = Math.Max(worstJitter, jitter);
            good = Math.Min(1000, good + 1);
            if (good >= 5 && now - goodSince >= 150)
            {
                recovering = false;
                bool adjusted = changedPace;
                changedPace = false;
                apiSpikes = jitterSpikes = 0;
                return adjusted ? PollTransition.Calibrated : PollTransition.Restored;
            }
        }
        else if (probing && now-stableSince >= 900)
        {
            probing = false;
        }
        else if (!probing && now-stableSince >= 2200 && now >= nextProbe && now-lastFault >= 2200)
        {
            if (tier > 0)
            {
                tier = 0;
                probing = true;
                stableSince = now;
                return PollTransition.FastProbe;
            }
        }
        return PollTransition.None;
    }

    public int Cadence(bool background)
    {
        if (tier == 1) return background ? 40 : 24;
        if (tier == 2) return background ? 56 : 40;
        if (tier == 3) return background ? 85 : 65;
        return background ? 32 : 10;
    }

    public int Delay(bool background)
    {
        if (!connected)
        {
            switch (absent)
            {
                case 0: case 1: return 65;
                case 2: return 125;
                case 3: return 240;
                case 4: return 450;
                default: return 1000;
            }
        }
        return Cadence(background);
    }
}
