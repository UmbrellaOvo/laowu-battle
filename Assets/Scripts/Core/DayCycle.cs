using System;

namespace LaoWu.Core
{
    /// <summary>
    /// Day/night timeline shared by the HUD and renderer: a 10-minute match runs day -> dusk -> night ->
    /// darkest at 8.25 min -> dawn at 10 min. TimeFlowMode: 0 default, 1 x1.5, 2 frozen at day, 3 hold midnight.
    /// </summary>
    public static class DayCycle
    {
        public const float DuskAt = 0.30f;
        public const float NightAt = 0.52f;
        public const float MidnightAt = 0.825f; // 8.25 min of a 10 min match
        public const float DawnAt = 0.94f;

        public static float Progress(float matchProgress, int timeFlowMode)
        {
            float p = matchProgress;
            if (p < 0f) p = 0f;
            if (p > 1f) p = 1f;
            switch (timeFlowMode)
            {
                case 1: return Math.Min(1f, p * 1.5f);
                case 2: return 0f;    // frozen at day
                case 3: return 0.88f; // held at the darkest hour
                default: return p;
            }
        }

        public static TimeOfDay PhaseAt(float p)
        {
            if (p < DuskAt) return TimeOfDay.Day;
            if (p < NightAt) return TimeOfDay.Dusk;
            if (p < MidnightAt) return TimeOfDay.Night;
            if (p < DawnAt) return TimeOfDay.Midnight;
            return TimeOfDay.Dawn;
        }
    }
}
