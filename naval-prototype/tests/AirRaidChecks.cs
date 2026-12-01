using System;
class AirRaidChecks
{
    static void Main()
    {
        if(NavalAirRaidMath.SupportDelay(0)!=60f||NavalAirRaidMath.SupportDelay(1)!=240f||NavalAirRaidMath.SupportDelay(.5f)!=150f)throw new Exception("Hidden random support interval");
        for(int wave=1;wave<=3;wave++)if((NavalAirRaidMath.Approach(wave,true)-NavalAirRaidMath.Approach(1,true)).sqrMagnitude>.0001f)throw new Exception("Support bearing must remain fixed");
        if(NavalAirRaidMath.SupportDelay(1)>NavalAirRaidMath.SupportDeadline||NavalAirRaidMath.SupportDeadline!=600f)throw new Exception("Ten-minute deadline");
        int aircraft=0;
        for(int wave=0;wave<NavalAirRaidMath.Waves;wave++)aircraft+=NavalAirRaidMath.AircraftInWave(wave);
        if(aircraft!=17||aircraft*NavalAirRaidMath.BombsPerAircraft!=68||
            NavalAirRaidMath.AircraftInWave(3)!=0)throw new Exception("Unexpected wave composition");
        var bomber=NavalAviationLoadouts.Aircraft(NavalAircraftType.Bomber);
        var attacker=NavalAviationLoadouts.Aircraft(NavalAircraftType.Attacker);
        if(bomber.Engines!=4||bomber.BombCount!=1||bomber.BombKg!=500||
           attacker.Engines!=2||attacker.BombCount!=2||attacker.BombKg!=100)
            throw new Exception("New aircraft loadouts");
        for(int total=2;total<=6;total++)
            for(int wave=0;wave<total;wave++)
                if(NavalAviationLoadouts.WaveSize(NavalAircraftType.Bomber,wave,total)!=2||
                   NavalAviationLoadouts.WaveSize(NavalAircraftType.Attacker,wave,total)!=4||
                   NavalAviationLoadouts.WaveSize(NavalAircraftType.Biplane,wave,total)!=(wave==0?5:6))
                    throw new Exception("New wave compositions");
        if(NavalAviationLoadouts.WaveSize(NavalAircraftType.Bomber,2,2)!=0)
            throw new Exception("No additional aircraft beyond the wave limit");

        for(int first=0;first<3;first++)
            for(int second=0;second<2;second++)
            {
                int used;
                var a=NavalAviationLoadouts.PickWave(0,first,out used);
                var b=NavalAviationLoadouts.PickWave(used,second,out used);
                var c=NavalAviationLoadouts.PickWave(used,0,out used);
                if(a==b||b==c||c==a||used!=7||NavalAviationLoadouts.AvailableWaveTypes(used)!=3)
                    throw new Exception("Every type appears in each group of three waves");
            }
        foreach(int mass in new[]{50,100,500})
        {
            var he=NavalAviationLoadouts.Bomb(mass,NavalBombType.HighExplosive);
            var ap=NavalAviationLoadouts.Bomb(mass,NavalBombType.ArmorPiercing);
            if(he.MassKg!=mass||ap.MassKg!=mass||he.Radius<=ap.Radius||he.Fragments<=ap.Fragments||
               ap.ArmorWear<=he.ArmorWear||he.InteriorReach!=0||ap.InteriorReach<=0)
                throw new Exception("High-explosive and armor-piercing effects should remain distinct");
        }
        var biplane=NavalAviationLoadouts.Aircraft(NavalAircraftType.Biplane);
        foreach (NavalAircraftPartKind part in Enum.GetValues(typeof(NavalAircraftPartKind)))
            if (biplane.Durability.PartHitPoints(part) >= attacker.Durability.PartHitPoints(part) ||
                attacker.Durability.PartHitPoints(part) >= bomber.Durability.PartHitPoints(part))
                throw new Exception("Larger aircraft must have more durable individual parts");
        if (biplane.Durability.HitPoints >= attacker.Durability.HitPoints ||
            attacker.Durability.HitPoints >= bomber.Durability.HitPoints ||
            !bomber.Durability.CanFly(50,bomber.MaxEngineHealth-8,true,true,0) ||
             bomber.Durability.CanFly(50,0,true,true,0) ||
             bomber.Durability.CanFly(50,bomber.MaxEngineHealth,false,true,0) ||
             bomber.Durability.CanFly(50,bomber.MaxEngineHealth,true,false,0) ||
             bomber.Durability.CanFly(0,bomber.MaxEngineHealth,true,true,0) ||
             bomber.Durability.CanFly(50,bomber.MaxEngineHealth,true,true,bomber.Durability.WingLossLimit))
            throw new Exception("Airframe health and independent critical failures");

        if (bomber.Attack.Style != NavalBombingStyle.Level || attacker.Attack.Style != NavalBombingStyle.LowPass ||
            biplane.Attack.Style != NavalBombingStyle.Dive || bomber.Attack.Spread <= biplane.Attack.Spread ||
            biplane.Attack.Spread <= attacker.Attack.Spread ||
            !bomber.Attack.CanRelease(30f,255f,0f) || bomber.Attack.CanRelease(30f,255f,-.5f) ||
            bomber.Attack.CanRelease(30f,90f,0f) || bomber.Attack.CanRelease(60f,255f,0f) ||
            !attacker.Attack.CanRelease(90f,35f,-.08f) || attacker.Attack.CanRelease(90f,90f,0f) ||
            !biplane.Attack.CanRelease(90f,65f,-.6f))
            throw new Exception("Bombing runs use distinct release envelopes and scatter");

        for(int height=12;height<=bomber.Attack.MaxReleaseHeight;height++)
        for(int speed=-35;speed<=-3;speed++)
        {
            float t=NavalAirRaidMath.FallTime(height,speed);
            if(t<=0f||Math.Abs(height+speed*t-.5f*9.81f*t*t)>.001f)
                throw new Exception("Bomb release does not reach the aiming plane");
        }
        Console.WriteLine("PASS: wave variation, payloads, aircraft durability, release envelopes and drop solutions.");
    }
}
