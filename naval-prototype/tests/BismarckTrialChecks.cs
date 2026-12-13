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

    private static void CheckTorpedoWing(NavalShipDefinition ship)
    {
        var hull=new NavalHull(ship);
        var grid=hull.Flood;
        for(int row=0;row<grid.Rows;row++)
        for(int col=0;col<grid.Columns;col++)
        {
            int i=row*grid.Columns+col;
            if(NavalBismarckLayout.ProtectedWingRow(row)&&(col==1||col==grid.Columns-3))grid.RightSill[i]=float.PositiveInfinity;
            if(NavalBismarckLayout.WingTransverseSeal(row,grid.X(i)))grid.ForwardSill[i]=float.PositiveInfinity;
        }
        Check(NavalBismarckLayout.HoldLane+NavalBismarckLayout.BulkheadDoorHalf<NavalBismarckLayout.InnerSide,
            "Passage doors stay entirely inboard of the torpedo wall");
        int centre=22*grid.Columns+grid.Columns-1;
        float water=0f;
        grid.UpdateFloorHeights(0f,-.2f,hull.Floor*ship.Scale,40f);
        for(int i=0;i<1300;i++){water+=grid.Add(centre,2f);grid.Spread(.02f,1f);}
        float isolated=0f;
        for(int row=20;row<=23;row++)for(int col=grid.Columns-2;col<grid.Columns;col++)isolated+=grid.Water[row*grid.Columns+col];
        Check(isolated>400f&&Math.Abs(isolated-water)<.02f&&Math.Abs(grid.Total-water)<.02f,
            "An intact torpedo wing contains even high heads and downhill inflow at the reported hit row");
        int breach=22*grid.Columns+grid.Columns-3;
        grid.RightSill[breach]=float.NegativeInfinity;
        for(int i=0;i<100;i++)grid.Spread(.02f,1f);
        Check(grid.Water[breach]>0f&&Math.Abs(grid.Total-water)<.02f,"Opening the inner wall admits water and conserves volume");
    }

    private static void CheckWingRepair(NavalShipDefinition ship)
    {
        const float radius=.8f;
        var plateSize=new UnityEngine.Vector3(.35f/ship.Scale,1.45f/ship.Scale,1.49f/ship.Scale);
        foreach(int side in new[]{-1,1})
        {
            foreach(float y in new[]{-.10f,.65f})
            {
                var hole=new UnityEngine.Vector3(side*2.9708f,y,9.34f);
                var aim=NavalRepairAim.BismarckShellPoint(ship,hole,plateSize,ship.HoldFloor);
                Check(Math.Abs(aim.z-hole.z)<.0001f&&Math.Abs(aim.y-hole.y)<.0001f&&Math.Abs(aim.x)<Math.Abs(hole.x),
                    "Logged torpedo hit stays at the damaged plate, outside the legacy hull length");
                UnityEngine.Vector3 stand;
                Check(NavalRepairWorkSites.BismarckShellStand(ship,hole,0,0,radius,out stand),
                    "There is a repair stand in the hit compartment");
                var goal=new NavalWalkPoint(stand.x,stand.y,stand.z);
                Check(NavalBismarckLayout.LowerWing(goal,ship)&&NavalCrewDeckSafety.Inside(stand.x,stand.z,ship,radius)&&
                    NavalRepairSite.WithinReach((aim.x-stand.x)*ship.Scale,(aim.y-stand.y)*ship.Scale-NavalRepairAim.HandHeight,(aim.z-stand.z)*ship.Scale),
                    "A full-size sailor on the lower deck can reach the plate from inside the torpedo wing");

                float gate=NavalBismarckLayout.WingPassageZ(hole.z);
                var inside=new NavalWalkPoint(side*NavalBismarckLayout.HoldLane,ship.HoldFloor,6f);
                var route=NavalSupplyRoutes.Plan(inside,goal,ship);
                bool crossed=false;
                for(int i=1;i<route.Count;i++)
                {
                    if(route[i-1].X*side>NavalBismarckLayout.InnerSide||route[i].X*side<=NavalBismarckLayout.InnerSide)continue;
                    Check(Math.Abs(route[i-1].Z-gate)<.0001f&&Math.Abs(route[i].Z-gate)<.0001f&&
                        NavalBismarckLayout.WingGateWaypoint(route[i-1],ship)&&NavalBismarckLayout.WingGateWaypoint(route[i],ship),
                        "Route crosses only at the door with precise arrival on both sides");
                    float openLeafEnd=NavalBismarckLayout.InnerSide+(NavalBismarckLayout.WingDoorWidth+radius)/ship.Scale;
                    Check(route[i].X*side>openLeafEnd&&route[i+1].X*side>openLeafEnd,
                        "The path turns outside the end of the fully open leaf");
                    crossed=true;
                }
                Check(crossed,"Repair work routes into the hit wing");
                var adjacent=new NavalWalkPoint(stand.x,stand.y,stand.z-.4f);
                foreach(var waypoint in NavalSupplyRoutes.Plan(adjacent,goal,ship))
                    Check(NavalBismarckLayout.LowerWing(waypoint,ship),"Moving within one compartment stays outside the inner wall");
            }
        }
        float cap=ship.HullHalfLength-.01f;
        var end=new UnityEngine.Vector3(0f,.65f,cap);
        var endAim=NavalRepairAim.BismarckShellPoint(ship,end,new UnityEngine.Vector3(.1f,.2f,.12f/ship.Scale),ship.HoldFloor);
        Check(endAim.z<cap&&Math.Abs(endAim.z-cap)*ship.Scale<.2f,"Actual end cap is recognised near the end of the 251 m hull");
        var seam=new UnityEngine.Vector3(2.97f,.81f,9.34f);
        var below=NavalRepairAim.BismarckShellPoint(ship,seam,plateSize,ship.HoldFloor);
        var above=NavalRepairAim.BismarckShellPoint(ship,seam,plateSize,.825f);
        Check(below.y<.825f-NavalBismarckLayout.DeckThickness(ship,1)&&above.y>.825f,
            "A shell plate crossing a deck seam is aimed at the exposed opening on either side");
    }

    private static void CheckSecondaryBattery(NavalShipDefinition ship)
    {
        const float radius=.8f;
        const float shieldRear=2.75f;
        float shieldEdge=NavalGunStationLayout.ShieldHalfWidth+NavalGunStationLayout.ShieldThickness*.5f;
        float sweep=(float)Math.Sqrt(shieldRear*shieldRear+shieldEdge*shieldEdge);
        for(int gun=0;gun<ship.GunCount;gun++)
        {
            float side=NavalShipDefinition.GunSide(gun);
            var mount=ship.GunPosition(gun);
            var post=ship.GunOperator(gun);
            Check((mount.x-post.x)*side*ship.Scale>sweep+radius,
                "The full shield sweep stays clear of the Bismarck gunner and weather-deck passage");
            Check(NavalCrewDeckSafety.Inside(mount.x,mount.z,ship,shieldEdge)&&
                NavalCrewDeckSafety.Inside(post.x,post.z,ship,radius),
                "Mount and full-size operator both fit on the weather deck");
            float muzzleX=Math.Abs(mount.x)+(ship.GunMuzzleZ*(float)Math.Cos(ship.GunTraverse*Math.PI/180.0)-.7f)/ship.Scale;
            Check(muzzleX>ship.HullHalfWidth(mount.z),"Both muzzles extend past the belt throughout the working sector");
            var from=new NavalWalkPoint(side*NavalBismarckLayout.WeatherGunWalkLane,ship.WeatherDeck,8.72f);
            var destination=new NavalWalkPoint(post.x,post.y,post.z);
            var route=NavalSupplyRoutes.Plan(from,destination,ship);
            Check(route.Count>0&&Math.Abs(route[route.Count-1].Z-post.z)<.0001f,"All six posts can be approached along their own side");
            foreach(var point in route)
                Check(Math.Abs(point.X)*ship.Scale<=Math.Abs(mount.x)*ship.Scale-sweep-radius,
                    "The logged approach past the forward secondary turret stays outside the shield envelope");
        }
    }

    private static void CheckCrewAndBallast(NavalShipDefinition ship)
    {
        int standbyCount=ship.CrewCount-ship.HeavyCrewCount;
        for(int i=0;i<standbyCount;i++)
        {
            var post=NavalShipDefinition.StandbyPost(ship,i);
            Check(NavalCrewDeckSafety.Inside(post.x,post.z,ship,.8f),"Every standby post accommodates a full-size sailor");
            for(int j=0;j<i;j++)
            {
                var previous=NavalShipDefinition.StandbyPost(ship,j);
                var delta=(post-previous)*ship.Scale;
                Check(delta.sqrMagnitude>=2.2f*2.2f,"Expanded roster has independent standby footprints");
            }
        }

        var dimensions=NavalBallastLayout.For(ship);
        float capacity=NavalBallastLayout.Capacity(ship);
        float baseY=ship.HoldFloor-NavalBallastLayout.BismarckRecess/ship.Scale;
        float end=dimensions.Z+dimensions.Length*.5f;
        Check(dimensions.X+dimensions.Width*.5f<Math.Min(ship.HullHalfWidth(end),ship.HullHalfWidth(-end)),
            "All four tanks fit inside the tapered hull");
        Check(baseY>ship.DesignWaterline-NavalBismarckLayout.Draft/ship.Scale&&
            NavalBallastLayout.TankSurface(dimensions.X,dimensions.Z,baseY,ship)<ship.HoldFloor,
            "Tanks are below the walking deck and above the keel");
        Check(Math.Abs(capacity-974.4f)<.01f,"Tank capacity follows the full submerged box volume");
        var hull=new NavalHull(ship);
        var tanks=new[]{new NavalBallastTank(capacity,-dimensions.X,-dimensions.Z),
            new NavalBallastTank(capacity,-dimensions.X,dimensions.Z),new NavalBallastTank(capacity,dimensions.X,-dimensions.Z),
            new NavalBallastTank(capacity,dimensions.X,dimensions.Z)};
        tanks[0].Receive(600f);
        tanks[1].Receive(600f);
        float before=SettledList(ship,tanks,baseY);
        var trim=new NavalBallastTrim();
        trim.Update(.05f,before,false,NavalBallastLayout.BismarckHeelEntry,NavalBallastLayout.BismarckHeelStop);
        Check(trim.WantsTransfer,"Automatic ballast responds to measurable list from sealed tanks alone");
        float moved=0f;
        for(int tick=0;tick<600;tick++)
            moved+=NavalBallastTransfer.Move(hull.Flood,tanks,true,NavalBallastLayout.BismarckTransferRate*.05f);
        float after=SettledList(ship,tanks,baseY);
        float total=0f;
        foreach(var tank in tanks)total+=tank.Water;
        Check(Math.Abs(total-1200f)<.05f&&Math.Abs(moved-540f)<.05f,"Half a minute of sealed transfer conserves mass");
        Console.WriteLine("Bismarck port list after 540 m3 transfer: "+before.ToString("F2")+" -> "+after.ToString("F2")+" degrees.");
        Check(after<before*.3f&&after<NavalBallastLayout.BismarckHeelStop,"Ship-scale transfer materially reduces a settled list");
    }

    private static float SettledList(NavalShipDefinition ship,NavalBallastTank[] tanks,float baseY)
    {
        var stability=ship.CreateStability();
        for(int frame=0;frame<800;frame++)
        {
            var mass=new NavalMassMoments();
            foreach(var tank in tanks)stability.AddTank(ref mass,tank,ship,baseY);
            stability.Step(.05f,mass,0f);
        }
        return Math.Abs(stability.Angle);
    }

    private static void CheckDamageControlRoutes(NavalShipDefinition ship)
    {
        foreach(int slot in new[]{1,2})
        {
            float side=slot==1?1f:-1f,z=NavalBismarckLayout.MainMount(slot).z;
            var start=new NavalWalkPoint(side*NavalBismarckLayout.WeatherGunWalkLane,ship.WeatherDeck,z-.37f);
            var goal=new NavalWalkPoint(start.X,start.Y,z+3.1f);
            var route=NavalSupplyRoutes.Plan(start,goal,ship);
            int outside=0;
            foreach(var point in route)
                if(point.X*side>NavalTurretAccessLayout.GroundDistance(ship,slot)+.2f&&
                    NavalCrewDeckSafety.Inside(point.X,point.Z,ship,.8f))outside++;
            Check(outside>=2,"The logged weather-deck route bypasses the raised turret stairs toward the bow");
            outside=0;
            foreach(var point in NavalSupplyRoutes.Plan(goal,start,ship))
                if(point.X*side>NavalTurretAccessLayout.GroundDistance(ship,slot)+.2f&&
                    NavalCrewDeckSafety.Inside(point.X,point.Z,ship,.8f))outside++;
            Check(outside>=1,"The return uses the same protected bypass");
        }
        var forwardBoards=NavalCargoLayout.Pickup(ship,NavalCargoLayout.Position(ship,7));
        Check((20.29f-forwardBoards.Z)*ship.Scale<16f&&NavalCrewDeckSafety.Inside(forwardBoards.X,forwardBoards.Z,ship,.8f),
            "The logged bow hits are close to a physically inboard supply of patch boards");
        var hullPoint=new UnityEngine.Vector3(.31f,.40f,20.29f);
        UnityEngine.Vector3 stand;
        Check(NavalRepairWorkSites.BismarckShellStand(ship,hullPoint,0,3,.8f,out stand)&&
            NavalCrewDeckSafety.Inside(stand.x,stand.z,ship,.8f),
            "The recorded bow hit has an inboard candidate clear of the taper");
    }

    public static void Main()
    {
        var ship=NavalShipDefinition.Battleship;
        var novik=NavalShipDefinition.Novik;
        Check(NavalTestWorld.BismarckTrialDestroyers==3&&NavalTestWorld.BismarckTrialWaves==8,"Trial opposition and increased raid length");
        int launched=0;
        for(int attack=0;attack<4;attack++)
        {
            int waves=NavalAirRaidMath.WavesToLaunch(true,launched,NavalTestWorld.BismarckTrialWaves);
            Check(waves==2,"Both waves launch in the same attack");
            launched+=waves;
        }
        Check(launched==NavalTestWorld.BismarckTrialWaves&&NavalAirRaidMath.WavesToLaunch(true,launched,launched)==0&&
            NavalAirRaidMath.WavesToLaunch(true,launched-1,launched)==1&&NavalAirRaidMath.WavesToLaunch(false,0,launched)==1,
            "No extra waves at the end and standard raids still launch one at a time");
        for(int i=1;i<NavalTestWorld.BismarckTrialDestroyers;i++)
        {
            var previous=NavalTestWorld.BismarckTrialSpawnOffset(i-1);
            var next=NavalTestWorld.BismarckTrialSpawnOffset(i);
            Check(next.x-previous.x>3f*novik.HullLength&&next.z>=1200f,"Destroyers start ahead in separate lanes");
        }
        Check(ship.HullLength==251f&&ship.HullBeam==36f,"Bismarck world dimensions");
        Check(Math.Abs(novik.HullLength-102.4f)<.001f&&novik.HullBeam==14f,"Novik dimensions stay unchanged");
        CheckSecondaryBattery(ship);
        CheckFloodStep(ship);
        CheckFloodStep(novik);
        CheckTorpedoWing(ship);
        CheckWingRepair(ship);
        float trim=NavalBismarckLayout.FloodTrimDegrees(2500f*60f/(ship.HullLength*.5f),1f);
        Check(trim>0f&&trim<1f&&NavalBismarckLayout.FloodTrimDegrees(-500f,1f)<0f,"Trim uses the battleship waterplane and follows the mass distribution");
        float bridge=NavalRaisedBridge.Center(ship),bruno=NavalCapitalLayout.Mount(ship,1).z;
        float barrelEnvelope=NavalGunDimensions.Muzzle(NavalGunDimensions.BismarckCalibre)*.74f+
            NavalBismarckLayout.TurretHouseScale*.22f*ship.Scale+1.6f;
        Check((bruno-bridge-NavalRaisedBridge.HalfDepth(ship))*ship.Scale>barrelEnvelope,
            "Bruno's full bore sweep clears the relocated bridge");
        Check(ship.CreateStability().Length==251&&Math.Abs(ship.CreateStability().Bottom-ship.DesignWaterline*ship.Scale+9.3)<.001,
            "Hydrostatic length and draft");
        Check(ship.CrewCount==56&&ship.CapitalTurretCount==4&&ship.GunCount==6,"Crews and batteries");
        CheckCrewAndBallast(ship);
        CheckDamageControlRoutes(ship);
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
        float cabinWidth=2f*NavalBismarckDirectorDeck.HalfWidth,cabinDepth=2f*NavalBismarckDirectorDeck.HalfDepth;
        Check(cabinWidth/NavalBismarckDirectorDeck.FloorPlateCount(cabinWidth)<=NavalHull.Cell&&
            cabinDepth/NavalBismarckDirectorDeck.FloorPlateCount(cabinDepth)<=NavalHull.Cell&&
            NavalBismarckDirectorDeck.FloorPlateCount(NavalBismarckDirectorDeck.LandingDepth)>=2,
            "Rangefinder cabin and its landing have independently destructible floor plates");
        float cabinFloor=NavalBismarckDirectorDeck.Floor(ship),floorThickness=NavalBismarckDirectorDeck.FloorThickness;
        Check(NavalDeckGapMath.IsDeckLayer(cabinFloor-floorThickness*.5f,floorThickness,ship),
            "Crew navigation recognizes holes in the raised rangefinder cabin floor");
        Check(NavalBismarckDirectorDeck.RoofWidth>NavalHull.Cell*2f&&NavalBismarckDirectorDeck.RoofDepth>NavalHull.Cell*2f&&
            Math.Abs((NavalBismarckDirectorDeck.RoofTop(ship)-NavalBismarckDirectorDeck.Floor(ship))*ship.Scale-
            NavalBismarckDirectorDeck.RoofHeight-NavalBismarckDirectorDeck.RoofThickness*ship.Scale*.5f)<.001f,
            "The armored roof spans several damage cells and supports the rangefinder mast");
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
