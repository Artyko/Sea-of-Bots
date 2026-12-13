using System;
class AirRaidChecks
{
    static void Main()
    {
        float lightTravel=NavalAirRaidMath.BombWaterTravel(50),heavyTravel=NavalAirRaidMath.BombWaterTravel(500);
        float heavyEntry=NavalAirRaidMath.BombWaterPenetration(500,0f);
        if(lightTravel<=0f||heavyTravel<=lightTravel||heavyEntry>=1f||
            NavalAirRaidMath.BombWaterPenetration(500,4f)>=heavyEntry||
            NavalAirRaidMath.BombWaterPenetration(500,4f)<=NavalAirRaidMath.BombWaterPenetration(50,4f)||
            NavalAirRaidMath.BombWaterDrag(500,.25f)<=NavalAirRaidMath.BombWaterDrag(50,.25f)||
            NavalAirRaidMath.BombWaterDrag(500,.25f)>=1f)
            throw new Exception("Bombs retain underwater motion and progressively lose penetration, with greater carry for heavier bombs");
        if(Math.Abs(NavalAirRaidMath.BombWaterTravel(50,4.8f,true)-9.8f)>.001f||
            NavalAirRaidMath.BombWaterTravel(50,4.8f,false)!=lightTravel||
            NavalAirRaidMath.BombWaterPenetration(50,4.8f)>=NavalAirRaidMath.BombWaterPenetration(50,0f))
            throw new Exception("Flooded holds grant local travel without extending open sea reach or restoring penetration");
        if(NavalAirRaidMath.SupportDelay(0)!=60f||NavalAirRaidMath.SupportDelay(1)!=240f||NavalAirRaidMath.SupportDelay(.5f)!=150f)throw new Exception("Hidden random support interval");
        for(int wave=1;wave<=3;wave++)if((NavalAirRaidMath.Approach(wave,true)-NavalAirRaidMath.Approach(1,true)).sqrMagnitude>.0001f)throw new Exception("Support bearing must remain fixed");
        if(NavalAirRaidMath.SupportDelay(1)>NavalAirRaidMath.SupportDeadline||NavalAirRaidMath.SupportDeadline!=600f)throw new Exception("Ten-minute deadline");
        int aircraft=0;
        for(int wave=0;wave<NavalAirRaidMath.Waves;wave++)aircraft+=NavalAirRaidMath.AircraftInWave(wave);
        if(aircraft!=17||aircraft*NavalAirRaidMath.BombsPerAircraft!=68||
            NavalAirRaidMath.AircraftInWave(3)!=0)throw new Exception("Unexpected wave composition");
        var bomber=NavalAviationLoadouts.Aircraft(NavalAircraftType.Bomber);
        var attacker=NavalAviationLoadouts.Aircraft(NavalAircraftType.Attacker);
        if(bomber.Engines!=4||bomber.BombCount!=2||bomber.BombKg!=500||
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
        var bomberMass=new[]{500,1000,250};
        var bomberCount=new[]{2,1,4};
        int payloadVariants=NavalAviationLoadouts.BomberPayloadVariants;
        if(payloadVariants!=bomberMass.Length)
            throw new Exception("All three bomber variants must be in the draw");
        for(int variant=0;variant<payloadVariants;variant++)
        {
            int firstChoice=NavalAviationLoadouts.BomberPayloadChoice(variant,-1);
            int mass;
            int bombs=NavalAviationLoadouts.BomberPayload(firstChoice,out mass);
            if(firstChoice!=variant||mass!=bomberMass[variant]||bombs!=bomberCount[variant]||bombs*mass!=1000)
                throw new Exception("Every bomber variant carries its assigned 1000 kg game payload");
            int remainingChoices=0;
            for(int roll=0;roll<payloadVariants-1;roll++)
            {
                int secondChoice=NavalAviationLoadouts.BomberPayloadChoice(roll,firstChoice);
                if(secondChoice<0||secondChoice>=payloadVariants)
                    throw new Exception("The wingman's payload must be a valid variant");
                remainingChoices|=1<<secondChoice;
            }
            if(remainingChoices!=((1<<payloadVariants)-1-(1<<firstChoice)))
                throw new Exception("The wingman must be able to draw either of the other variants");
        }
        if(bomber.Attack.Spread!=20f)throw new Exception("Level bombers must use the reduced scatter");
        float fallTime=NavalAirRaidMath.FallTime(255f,-1.5f);
        var targetVelocity=new UnityEngine.Vector3(7f,3f,0f);
        var forward=new UnityEngine.Vector3(0f,0f,1f);
        foreach(int count in new[]{1,2,4})
        for(int released=0;released<count;released++)
        {
            var offset=NavalAirRaidMath.LevelBombOffset(targetVelocity,forward,fallTime,released,count-released);
            if(Math.Abs(offset.x-7f*fallTime)>.001f||offset.y!=0f||
               Math.Abs(offset.z-(released-(count-1)*.5f)*8f)>.001f)
                throw new Exception("Level bombing must lead the moving ship and center the stick along its deck");
        }
        foreach(int mass in new[]{50,100,250,500,1000})
        {
            var he=NavalAviationLoadouts.Bomb(mass,NavalBombType.HighExplosive);
            var ap=NavalAviationLoadouts.Bomb(mass,NavalBombType.ArmorPiercing);
            if(he.MassKg!=mass||ap.MassKg!=mass||he.Radius<=ap.Radius||he.Fragments<=ap.Fragments||
               ap.ArmorWear<=he.ArmorWear)
                throw new Exception("High-explosive and armor-piercing effects should remain distinct");
        }
        var biplane=NavalAviationLoadouts.Aircraft(NavalAircraftType.Biplane);
        foreach(var type in new[]{biplane,attacker,bomber})
            if(type.Durability.CanFly(type.Durability.HitPoints,type.MaxEngineHealth,true,true,0,false))
                throw new Exception("A healthy pilot and engines cannot keep an aircraft airborne without tail controls");
        foreach(var ship in new[]{NavalShipDefinition.Battleship,NavalShipDefinition.Novik,NavalShipDefinition.Dreadnought})
        {
            float low=float.PositiveInfinity,high=float.NegativeInfinity;
            for(int pair=0;pair<3;pair++)for(int wing=0;wing<2;wing++)
            {
                var aim=NavalAirRaidMath.BombingOffset(ship,1,pair,wing);
                if(Math.Abs(aim.z)>=ship.HullLength*.5f||Math.Abs(aim.x)>=ship.HullHalfWidth(aim.z/ship.Scale)*ship.Scale)
                    throw new Exception("Bombing aim lies outside the target deck");
                low=Math.Min(low,aim.z);high=Math.Max(high,aim.z);
            }
            if(low>ship.HullLength*-.30f||high<ship.HullLength*.30f)throw new Exception("A wave targets the bow and stern as well as midships");
        }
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
            biplane.Attack.Style != NavalBombingStyle.Dive ||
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
