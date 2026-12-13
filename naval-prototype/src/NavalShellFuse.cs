public static class NavalShellFuse
{
    public const float Seconds=2f;
    internal enum Flight { Moving, Waiting, Detonate, Expired }

    internal static Flight FlightAt(bool armed,float now,float detonateAt,float expires,bool stoppedInWater)
    {
        if(armed&&now>=detonateAt)return Flight.Detonate;
        if(!armed&&now>=expires)return Flight.Expired;
        return stoppedInWater?Flight.Waiting:Flight.Moving;
    }
    public static NavalPenetrationMaterial ContactMaterial(bool armored,bool metallic,bool equipment)
    {return NavalArmorMath.Material(armored,metallic,equipment&&metallic);}
    public static bool Arms(bool mainCaliber,NavalPenetrationMaterial material,float residual,bool priorMetal)
    {
        if(residual<=.05f||material==NavalPenetrationMaterial.Wood)return false;
        return !mainCaliber||material==NavalPenetrationMaterial.Armor||priorMetal;
    }
    // Adjacent cells of one plate must not count as two obstacles.
    public static bool SeparateMetal(float planeDistance,float travel,bool sameHullShell,bool differentFace=false)
    {
        if(sameHullShell)return travel>NavalArmorMath.EntryPlateSeamDistance&&planeDistance>.25f;
        return planeDistance>.25f||differentFace&&travel>.60f;
    }
}

internal struct NavalAirBombFuse
{
    internal static bool IsEntrySeam(bool armingOuterShell,bool contactOuterShell,float planeDistance,float travel)
    {
        return armingOuterShell&&planeDistance<=.25f&&NavalArmorMath.IsEntryPlateSeam(travel,contactOuterShell,false);
    }

    internal static bool IsContinuedRoofPenetration(bool sameRoof,float planeDistance,float travel)
    {return sameRoof&&planeDistance<=1.35f&&travel<=3.5f;}

    private float detonatesAt;
    public bool Armed {get{return detonatesAt>0f;}}

    public bool TryArm(NavalPenetrationMaterial material,float residual,bool separateMetal,float age)
    {
        if(Armed||!NavalShellFuse.Arms(true,material,residual,separateMetal))return false;
        detonatesAt=age+NavalShellFuse.Seconds;
        return true;
    }

    public float LimitStep(float age,float step)
    {return Armed?System.Math.Min(step,System.Math.Max(0f,detonatesAt-age)):step;}

    public bool Expired(float age)
    {return Armed&&age>=detonatesAt;}
}
