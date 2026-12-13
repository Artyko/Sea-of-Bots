using System;
using UnityEngine;
// Inner shell face avoids aiming through the intact edge of the deck slab.
public static class NavalRepairAim
{
 public const float HandHeight=1.6f;
 public static float InnerSide(float x,float halfWidth,float scale)
 {return Math.Sign(x)*(halfWidth-.125f-.06f/scale);}
 public static float InnerEnd(float z,float scale,float halfLength=BoatDimensions.HalfLength)
 {return Math.Sign(z)*(halfLength-.125f-.06f/scale);}
 public static bool AtSide(float x,float halfWidth){return Math.Abs(x)>halfWidth-.2f;}
 public static bool AtEnd(float z,float halfLength=BoatDimensions.HalfLength){return Math.Abs(z)>halfLength-.2f;}

 // Use the physical inner face of the plate, including at the tapered ends.
 internal static Vector3 BismarckShellPoint(NavalShipDefinition ship,Vector3 centre,Vector3 size,float standY)
 {
    float clearance=.06f/ship.Scale;
    float keel=ship.DesignWaterline-NavalBismarckLayout.Draft/ship.Scale;
    if(centre.y<keel)
        centre.y+=size.y*.5f+clearance;
    else if(Math.Abs(centre.z)>ship.HullHalfLength-.36f/ship.Scale)
        centre.z-=Math.Sign(centre.z)*(size.z*.5f+clearance);
    else
        centre.x-=Math.Sign(centre.x)*(size.x*.5f+clearance);

    float bottom=centre.y-size.y*.5f,top=centre.y+size.y*.5f;
    for(int deck=1;deck<ship.DeckCount;deck++)
    {
        float surface=NavalBismarckLayout.Deck(ship,deck);
        float underside=surface-NavalBismarckLayout.DeckThickness(ship,deck);
        if(bottom<underside-clearance&&top>surface+clearance)
            centre.y=standY>=surface-clearance?Math.Max(centre.y,surface+clearance):Math.Min(centre.y,underside-clearance);
    }
    return centre;
 }
}
