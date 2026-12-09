using System;

public enum NavalAircraftType { Biplane, Attacker, Bomber }
public enum NavalBombType { HighExplosive, ArmorPiercing }

public enum NavalBombingStyle { Dive, LowPass, Level }
public enum NavalAircraftPartKind { Structure, LeftWing, RightWing, Engine, Pilot, Core, TailStructure, Tailplane, TailFin }

public struct NavalAirframeDurability
{
    public readonly int HitPoints, WingLossLimit;
    private readonly int core, structure, wing, engine, pilot;

    internal NavalAirframeDurability(int hitPoints, int core, int structure, int wing, int engine, int pilot, int wingLossLimit)
    {
        HitPoints = hitPoints;
        this.core = core;
        this.structure = structure;
        this.wing = wing;
        this.engine = engine;
        this.pilot = pilot;
        WingLossLimit = wingLossLimit;
    }

    public int PartHitPoints(NavalAircraftPartKind part)
    {
        switch (part)
        {
            case NavalAircraftPartKind.Core: return core;
            case NavalAircraftPartKind.LeftWing:
            case NavalAircraftPartKind.RightWing: return wing;
            case NavalAircraftPartKind.Engine: return engine;
            case NavalAircraftPartKind.Pilot: return pilot;
            default: return structure;
        }
    }

    public bool CanFly(int hitPoints, int engineHitPoints, bool pilotAlive, bool coreIntact, int wingPanelsLost,bool tailControls=true)
    {
        return hitPoints > 0 && engineHitPoints > 0 && pilotAlive && coreIntact && tailControls && wingPanelsLost < WingLossLimit;
    }
}

public struct NavalBombingRun
{
    public readonly NavalBombingStyle Style;
    public readonly float StartDistance, PassAltitude, ReleaseDistance, MinReleaseHeight, MaxReleaseHeight, Spread, ReleaseInterval;

    internal NavalBombingRun(NavalBombingStyle style, float startDistance, float altitude, float releaseDistance,
        float minReleaseHeight, float maxReleaseHeight, float spread, float interval)
    {
        Style = style;
        StartDistance = startDistance;
        PassAltitude = altitude;
        ReleaseDistance = releaseDistance;
        MinReleaseHeight = minReleaseHeight;
        MaxReleaseHeight = maxReleaseHeight;
        Spread = spread;
        ReleaseInterval = interval;
    }

    public bool CanRelease(float distance, float height, float pitch)
    {
        return distance <= ReleaseDistance && height >= MinReleaseHeight && height <= MaxReleaseHeight &&
            (Style != NavalBombingStyle.Level || Math.Abs(pitch) <= .15f);
    }
}

public struct NavalAircraftProfile
{
    public readonly int Engines, BombCount, BombKg;
    public readonly float Speed, ExitSpeed, ApproachHeight;
    public readonly NavalAirframeDurability Durability;
    public readonly NavalBombingRun Attack;

    internal NavalAircraftProfile(int engines, int bombs, int mass, float speed, float exitSpeed,
        float approachHeight, NavalAirframeDurability durability, NavalBombingRun attack)
    {
        Engines = engines;
        BombCount = bombs;
        BombKg = mass;
        Speed = speed;
        ExitSpeed = exitSpeed;
        ApproachHeight = approachHeight;
        Durability = durability;
        Attack = attack;
    }

    public int MaxEngineHealth { get { return Engines * Durability.PartHitPoints(NavalAircraftPartKind.Engine); } }
}

public struct NavalBombProfile
{
    public readonly int MassKg, Fragments;
    public readonly NavalBombType Type;
    public readonly float Radius, Damage, ArmorWear, EffectSize;

    internal NavalBombProfile(int mass, NavalBombType type, float radius, float damage, float armorWear,
        int fragments, float effectSize)
    {
        MassKg = mass;
        Type = type;
        Radius = radius;
        Damage = damage;
        ArmorWear = armorWear;
        Fragments = fragments;
        EffectSize = effectSize;
    }
}

public static class NavalAviationLoadouts
{
    public const int BomberPayloadVariants = 3;

    public static NavalAircraftProfile Aircraft(NavalAircraftType type)
    {
        switch (type)
        {
            case NavalAircraftType.Bomber:
                return new NavalAircraftProfile(4, 2, 500, 54f, 60f, 255f,
                    new NavalAirframeDurability(68, 18, 6, 3, 8, 3, 34),
                    new NavalBombingRun(NavalBombingStyle.Level, 490f, 255f, 42f, 205f, 315f, 20f, .40f));
            case NavalAircraftType.Attacker:
                return new NavalAircraftProfile(2, 2, 100, 70f, 79f, 145f,
                    new NavalAirframeDurability(38, 10, 4, 2, 6, 2, 26),
                    new NavalBombingRun(NavalBombingStyle.LowPass, 630f, 30f, 155f, 20f, 62f, 18f, .34f));
            default:
                return new NavalAircraftProfile(1, NavalAirRaidMath.BombsPerAircraft, 50, 62f, 70f, 165f,
                    new NavalAirframeDurability(20, 5, 2, 1, 4, 1, 22),
                    new NavalBombingRun(NavalBombingStyle.Dive, 340f, 10f, 125f, 12f, 95f, 36f, .24f));
        }
    }

    public static int BomberPayloadChoice(int availableIndex, int excludedChoice)
    {
        return excludedChoice >= 0 && availableIndex >= excludedChoice ? availableIndex + 1 : availableIndex;
    }

    public static int BomberPayload(int choice, out int mass)
    {
        switch (choice)
        {
            case 0: mass=500; return 2;
            case 1: mass=1000; return 1;
            case 2: mass=250; return 4;
            default: throw new ArgumentOutOfRangeException("choice");
        }
    }

    public static int WaveSize(NavalAircraftType type, int wave, int total)
    {
        if (wave < 0 || wave >= total) return 0;
        if (type == NavalAircraftType.Bomber) return 2;
        if (type == NavalAircraftType.Attacker) return 4;
        return NavalAirRaidMath.AircraftInWave(wave, total);
    }

    // One game balance table for all bomb effects. It deliberately does not model real ordnance.
    public static NavalBombProfile Bomb(int mass, NavalBombType type)
    {
        bool ap = type == NavalBombType.ArmorPiercing;
        switch (mass)
        {
            case 1000: return ap ? new NavalBombProfile(mass, type, 4.65f, 10.1f, 6.7f, 24, 2.10f)
                                 : new NavalBombProfile(mass, type, 7.8f, 11.6f, 5.8f, 40, 2.55f);
            case 250: return ap ? new NavalBombProfile(mass, type, 2.95f, 6.9f, 5.5f, 17, 1.38f)
                                : new NavalBombProfile(mass, type, 5.05f, 7.9f, 4.65f, 29, 1.65f);
            case 500: return ap ? new NavalBombProfile(mass, type, 3.65f, 8.5f, 5.8f, 20, 1.65f)
                                : new NavalBombProfile(mass, type, 6.20f, 9.5f, 4.9f, 32, 2.0f);
            case 100: return ap ? new NavalBombProfile(mass, type, 2.25f, 5.4f, 5.2f, 14, 1.10f)
                                : new NavalBombProfile(mass, type, 3.95f, 6.2f, 4.4f, 26, 1.25f);
            default:  return ap ? new NavalBombProfile(50, type, 1.70f, 4.5f, 4.6f, 12, .85f)
                                : new NavalBombProfile(50, type, 3.10f, 5.2f, 4.2f, 24, 1f);
        }
    }

    public static NavalAircraftType PickWave(int used, int index, out int nextUsed)
    {
        used &= 7;
        if (used == 7) used = 0;
        for (int i = 0; i < 3; i++)
        {
            int bit = 1 << i;
            if ((used & bit) != 0) continue;
            if (index-- > 0) continue;
            nextUsed = used | bit;
            return (NavalAircraftType)i;
        }
        throw new ArgumentOutOfRangeException("index");
    }

    public static int AvailableWaveTypes(int used)
    {
        used &= 7;
        if (used == 7) return 3;
        return 3 - (used & 1) - ((used >> 1) & 1) - ((used >> 2) & 1);
    }
}
