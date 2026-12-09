using System;

public static class BismarckTrialChecks
{
    private static void Check(bool passed,string name)
    {if(!passed)throw new Exception(name);}

    private static void CheckFloodStep(NavalShipDefinition ship)
    {
        var hull=new NavalHull(ship);
        var grid=hull.Flood;
        grid.UpdateFloorHeights(0f,0f,hull.Floor*ship.Scale,40f);
        grid.Spread(.02f,1f);
        int firstInLastRow=(grid.Rows-1)*grid.Columns;
        int cell=grid.Index(0f,grid.Z(firstInLastRow));
        float volume=grid.Add(cell,10f);
        Check(cell>=firstInLastRow&&volume>0f,"The last hydraulic row accepts water");
        grid.UpdateFloorHeights(0f,0f,hull.Floor*ship.Scale,40f);
        grid.Spread(.02f,1f);
        Check(grid.Water[cell]<volume&&Math.Abs(grid.Total-volume)<.001f,
            "The hull flood step reaches the last row and conserves water");
    }

    public static void Main()
    {
        var ship=NavalShipDefinition.Battleship;
        var novik=NavalShipDefinition.Novik;
        Check(ship.HullLength==251f&&ship.HullBeam==36f,"Bismarck world dimensions");
        Check(Math.Abs(novik.HullLength-102.4f)<.001f&&novik.HullBeam==14f,"Novik dimensions stay unchanged");
        CheckFloodStep(ship);
        CheckFloodStep(novik);
        Check(ship.CreateStability().Length==251&&Math.Abs(ship.CreateStability().Bottom-ship.DesignWaterline*ship.Scale+9.3)<.001,
            "Hydrostatic length and draft");
        Check(ship.CrewCount==28&&ship.CapitalTurretCount==4&&ship.GunCount==6,"Crews and batteries");
        float angle;
        Check(NavalBismarckLayout.SecondaryCalibre==150&&ship.GunRange==NavalMainBatteryMath.MaximumRange&&
            NavalBattleMath.FiringAngle(ship.GunRange,0f,ship.ProjectileSpeed,out angle)&&angle<=NavalGunneryMath.MaximumPitch,
            "Bismarck secondary armament actually reaches the ironclad main battery range");
        for(int branch=0;branch<3;branch++)
        {
            var screw=NavalBismarckLayout.PropellerCentre(branch);
            Check(screw.z+.60f/ship.Scale< -ship.HullHalfLength||Math.Abs(screw.x)-2.15f/ship.Scale>ship.HullHalfWidth(screw.z+.60f/ship.Scale),
                "Propellers and their blade envelopes are outside the stern plating");
        }
        for(int side=-1;side<=1;side+=2)for(int metres=70;metres<=125;metres++)
        {
            float z=side*metres/ship.Scale;
            float width=ship.HullHalfWidth(z);
            bool inside=true,outside=false;
            for(int plane=0;plane<NavalBismarckLayout.WaterSidePlanes;plane++)
            {
                inside&=NavalBismarckLayout.WaterSideDistance(Math.Max(0f,width-.33f/ship.Scale),z,plane)<0f;
                outside|=NavalBismarckLayout.WaterSideDistance(width+.02f/ship.Scale,z,plane)>=0f;
            }
            Check(inside&&outside,"Water mask follows both tapered ends within the shell");
        }
        for(int metres=-121;metres<=121;metres++)
            Check(Math.Abs(NavalWater.GridOrigin(metres,true)-metres)+ship.HullLength*.5f<150f,"Near water mesh encloses both ends across origin snaps");
        Check(NavalGunDimensions.BismarckCalibre==460&&NavalGunDimensions.CapitalCalibre==305&&
            NavalBismarckLayout.MainBatteryPower>NavalCapitalLayout.Power,"The two ships use distinct guns and shell power");
        Check(NavalArmorMath.InternalBlastWorldRadius(17f,10f,NavalBismarckLayout.MainBatteryBurstRadius)>
            1.8f*NavalArmorMath.InternalBlastWorldRadius(NavalCapitalLayout.Power,6f),"Separate absolute radius for the Bismarck internal burst");
        Check(NavalAntiAircraft.RangeFor(105)>1200f&&NavalAntiAircraft.RangeFor(37)>NavalAntiAircraft.RangeFor(20),"Heavy AA engages earlier than the short-range battery");
        float pitch=NavalHull.Cell*NavalShipDefinition.Dreadnought.Scale;
        Check(Math.Abs(pitch-NavalBismarckLayout.DamagePitch)<.00001f&&Math.Abs(pitch-1.5f)<.00001f,"Shared real-space Dreadnought damage pitch");
        foreach(float span in new[]{ship.HullLength,ship.HullBeam,(ship.RimY-ship.DesignWaterline)*ship.Scale+NavalBismarckLayout.Draft,4.2f,.25f})
        {
            int count=NavalBismarckLayout.DamageCells(span);
            Check(span/count<=pitch+.00001f&&(count==1||span/(count-1)>pitch),"Every damage panel uses the minimum number of cells at or below Dreadnought pitch");
        }
        Check(!ship.Destroyer&&ship.MaxSailingSpeed<novik.MaxSailingSpeed,"Independent battleship profile");
        Check(NavalCrewDeckSafety.Inside(0,100f/ship.Scale,ship,.8f),"Bow approach lies on the long deck");
        Check(!NavalCrewDeckSafety.Inside(0,126f/ship.Scale,ship,.8f),"Beyond bow is outside the deck");
        foreach(int direction in new[]{-1,1})
        {
            Check(NavalRiderSupportMath.NearShip(0f,direction*100f/ship.Scale,.4f,ship.Scale,
                ship.HullHalfLength,ship.HullBeam/(2f*ship.Scale)),"Rider receives a support probe near either end");
            Check(!NavalRiderSupportMath.NearShip(0f,direction*130f/ship.Scale,.4f,ship.Scale,
                ship.HullHalfLength,ship.HullBeam/(2f*ship.Scale)),"Rider beyond either end receives no support probe");
        }

        for(int slot=0;slot<ship.CapitalTurretCount;slot++)
        {
            var mount=NavalCapitalLayout.Mount(ship,slot);
            Check(NavalCapitalLayout.Bears(ship,slot,90f)&&NavalCapitalLayout.Bears(ship,slot,-90f),"Broadside arcs");
            Check((slot<2?1:-1)*mount.z>9,"Turret pair placement");
            var end=NavalTurretAccessLayout.Entry(ship,slot);
            Check(end.Count>4&&end[end.Count-1].y>ship.WeatherDeck,"Access takes operator inside the turret");
        }
        for(int mount=0;mount<16;mount++)
        {
            var point=NavalBismarckLayout.AA(mount,ship);
            Check(NavalCrewDeckSafety.Inside(point.x,point.z,ship,.8f),"AA mount has deck support");
            if(mount<8)
            {
                var watch=NavalBismarckLayout.AirWatch(mount,ship);
                var post=NavalBismarckLayout.AAPost(NavalBismarckLayout.AAGroupMount(mount),ship);
                var approach=NavalSupplyRoutes.Plan(new NavalWalkPoint(watch.x,watch.y,watch.z),new NavalWalkPoint(post.x,post.y,post.z),ship);
                Check(NavalCrewDeckSafety.Inside(watch.x,watch.z,ship,.8f)&&approach.Count==1,"Air watch has a direct same-deck approach");
            }
        }
        var observer=NavalBismarckDirectorDeck.Post(ship);
        var weather=new NavalWalkPoint(1.65f,ship.WeatherDeck,-8.25f);
        var up=NavalSupplyRoutes.Plan(weather,observer,ship);
        var down=NavalSupplyRoutes.Plan(observer,weather,ship);
        Check(up.Count>=NavalBismarckDirectorDeck.Steps&&up[up.Count-1].Y==observer.Y&&
            down.Count>=NavalBismarckDirectorDeck.Steps&&down[down.Count-1].Y==ship.WeatherDeck,"Raised observer cabin has a route in both directions");
        Check(NavalBismarckDirectorDeck.DoorHalf*2f*ship.Scale>1.8f&&NavalBismarckDirectorDeck.RoofHeight-.44f>2.65f,
            "Cabin doorway clears a full-size sailor");
        foreach(int sign in new[]{-1,1})
        {
            float z=sign*100f/ship.Scale;
            Check(NavalHoldEscapeRules.InHold(1.70f,ship.HoldFloor,z,ship.HoldFloor,ship.WeatherDeck,
                ship.HullHalfWidth(z),ship.HullHalfLength,.12f/ship.Scale),"Real hold extends through bow and stern beyond the old rescue boundary");
            Check(!NavalHoldEscapeRules.InHold(ship.HullHalfWidth(z)+.1f,ship.HoldFloor,z,ship.HoldFloor,ship.WeatherDeck,
                ship.HullHalfWidth(z),ship.HullHalfLength,.12f/ship.Scale),"A sailor beyond the local shell is outside the hold");
            Check(!NavalLedgeRecoveryMath.Detached(1.70f,ship.WeatherDeck,z,ship.HullHalfWidth(z),ship.WeatherDeck,ship.Scale,ship.HullHalfLength),
                "A sailor on the long weather deck does not trigger reattachment to the middle of the ship");
        }
        var wing=new NavalWalkPoint(2.57f,ship.HoldFloor,-.65f);
        var hold=new NavalWalkPoint(NavalBismarckLayout.HoldLane,ship.HoldFloor,-2f);
        var wingRoute=NavalSupplyRoutes.Plan(hold,wing,ship);
        float gate=NavalBismarckLayout.WingPassageZ(wing.Z);
        bool gateFound=false;
        for(int i=1;i<wingRoute.Count;i++)if(wingRoute[i-1].X<NavalBismarckLayout.InnerSide&&wingRoute[i].X>NavalBismarckLayout.InnerSide)
            gateFound|=Math.Abs(wingRoute[i].Z-gate)<.0001f&&Math.Abs(wingRoute[i-1].Z-gate)<.0001f;
        Check(gateFound,"Lower hull repair accesses the torpedo wing through a physical gate");
        Check(NavalBallastLayout.Surface(1.70f,3.55f,ship.HoldFloor,ship)==ship.HoldFloor,"Double-bottom ballast leaves the hold route at deck level");
        float[] floors={ship.HoldFloor,.825f,ship.WeatherDeck};
        for(int start=0;start<3;start++)
        for(int finish=0;finish<3;finish++)
        {
            var a=new NavalWalkPoint(-1.72f,floors[start],-10f);
            var b=new NavalWalkPoint(-1.72f,floors[finish],15f);
            var route=NavalShipRoutes.Plan(a,b,ship);
            Check(route.Count>0&&route[route.Count-1].Y==b.Y,"Each deck pair is connected");
            if(start==finish)continue;
            bool stair=false;
            foreach(var waypoint in route)stair|=NavalBismarckLayout.StairPassage(waypoint,ship)>=0;
            Check(stair,"Deck transitions use a physical stair lane");
        }
        NavalEra era;string error;
        Check(NavalEraMarker.TryResolve(new[]{NavalEraMarker.BismarckWater},out era,out error)&&era==NavalEra.Steam,"Trial map marker");
        Check(!NavalEraMarker.TryResolve(new[]{NavalEraMarker.BismarckWater,NavalEraMarker.SteamWater},out era,out error),"Duplicate water marker");
        NavalSessionSettings.Configure(NavalEra.Steam);
        var prior=NavalSessionSettings.PlayerShip;
        NavalSessionSettings.Configure(NavalEra.Steam,true);
        Check(NavalSessionSettings.PlayerShip==ship&&NavalSessionSettings.EnemyShip==novik,"Trial map matchup");
        NavalSessionSettings.Configure(NavalEra.Steam);
        Check(NavalSessionSettings.PlayerShip==prior,"Exiting restores the previous fleet profile");
        Console.WriteLine("PASS: Bismarck scale and Dreadnought damage pitch, full-grid flooding, AA watch approaches, double-bottom clearance, wing repair gates and deck routes.");
    }
}
