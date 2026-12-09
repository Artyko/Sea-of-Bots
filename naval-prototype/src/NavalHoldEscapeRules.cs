using System;
public static class NavalHoldEscapeRules
{
    public static bool InHold(float x,float y,float z,float holdFloor=BoatDimensions.HoldFloor,float weatherDeck=.825f)
    {return InHold(x,y,z,holdFloor,weatherDeck,BoatDimensions.HalfWidth,BoatDimensions.HalfLength,.1f);}

    public static bool InHold(float x,float y,float z,float holdFloor,float weatherDeck,float halfWidth,float halfLength,float margin)
    {
        return Math.Abs(x)<halfWidth-margin&&Math.Abs(z)<halfLength-margin&&
            y>=holdFloor-0.3f&&y<(weatherDeck==.825f?.6f:weatherDeck-.225f);
    }
}
