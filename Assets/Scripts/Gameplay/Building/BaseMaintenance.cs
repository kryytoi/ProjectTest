using System;

namespace ProjectTest.Gameplay
{
    // Persist absolute seconds so offline time and server time follow the same rules.
    [Serializable]
    public sealed class BaseMaintenance
    {
        public string id, cupboardId;
        public long deadline, paidUntil;
        public bool raided;

        public static BaseMaintenance Start(long now, int graceSeconds) => new BaseMaintenance
        {
            id = Guid.NewGuid().ToString("N"), deadline = now + Math.Max(1, graceSeconds)
        };
        public void LoseCupboard(long now, int raidSeconds)
        {
            cupboardId = null; paidUntil = 0; raided = true;
            deadline = now + Math.Max(1, raidSeconds);
        }
        public bool Expired(long now) => deadline > 0 && now >= deadline;

        // The current unit is charged up front. Fuel in reserve remains transferable.
        // Catch-up consumes all elapsed periods at once, even after long offline gaps.
        public bool Advance(long now, BuildingPieceState cupboard, int emberSeconds, int graceSeconds)
        {
            if (Expired(now) || paidUntil > now) return false;
            long period = Math.Max(1, emberSeconds);
            long start = paidUntil > 0 ? paidUntil : now;
            int fuel = cupboard?.Embers ?? 0;
            bool changed = false;
            if (fuel > 0)
            {
                int burn = (int)Math.Min(fuel, 1 + (now - start) / period);
                cupboard.Burn(burn);
                paidUntil = start + period * burn;
                raided = false; deadline = 0; changed = true;
            }
            if (paidUntil > 0 && paidUntil <= now)
            {
                deadline = paidUntil + Math.Max(1, graceSeconds);
                paidUntil = 0; changed = true;
            }
            return changed;
        }

        public string Status(long now, int fuel, int emberSeconds)
        {
            if (paidUntil > now)
                return "Содержание ещё " + TimeLeft(paidUntil - now + (long)fuel * Math.Max(1, emberSeconds))
                    + "   •   В запасе " + fuel + " эмб.";
            string reason = raided ? "После рейда" : string.IsNullOrEmpty(cupboardId) ? "Нужен эмбер-шкаф" : "Шкаф без топлива";
            return reason + "   •   До разрушения " + TimeLeft(deadline - now);
        }
        public static string TimeLeft(long seconds)
        {
            long s = Math.Max(0, seconds);
            return (s / 3600).ToString("00") + ":" + ((s / 60) % 60).ToString("00") + ":" + (s % 60).ToString("00");
        }
    }
}
