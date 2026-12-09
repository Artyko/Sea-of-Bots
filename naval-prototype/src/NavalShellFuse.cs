public static class NavalShellFuse
{
    public const float Seconds=2f;
    public static NavalPenetrationMaterial ContactMaterial(bool armored,bool metallic,bool equipment)
    {return NavalArmorMath.Material(armored,metallic,equipment&&metallic);}
    public static bool Arms(bool mainCaliber,NavalPenetrationMaterial material,float residual,bool priorMetal)
    {
        if(residual<=.05f||material==NavalPenetrationMaterial.Wood)return false;
        return !mainCaliber||material==NavalPenetrationMaterial.Armor||priorMetal;
    }
    // Adjacent cells of one plate must not count as two obstacles.
    public static bool SeparateMetal(float planeDistance,float travel,bool sameHullShell)
    {return planeDistance>.25f&&(!sameHullShell||travel>NavalArmorMath.EntryPlateSeamDistance);}
}

internal struct NavalAirBombFuse
{
    internal static bool IsEntrySeam(bool armingOuterShell,bool contactOuterShell,float planeDistance,float travel)
    {
        return armingOuterShell&&planeDistance<=.25f&&NavalArmorMath.IsEntryPlateSeam(travel,contactOuterShell,false);
    }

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
