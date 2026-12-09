using System.Collections.Generic;
using UnityEngine;

public sealed partial class NavalSteamPlant
{
    private Vector3[] oilBoilerPositions;
    private readonly NavalRepairableMechanism[] bismarckGenerators=new NavalRepairableMechanism[2];
    public float BismarckElectricSupply
    {
        get
        {
            if(bismarckGenerators[0]==null)return 1f;
            int active=(bismarckGenerators[0].Functional?1:0)+(bismarckGenerators[1].Functional?1:0);
            return active==2?1f:active==1?.75f:.25f;
        }
    }
    public float BismarckDifferentialRudder
    {
        get
        {
            if(oilTurbines.Count<3)return 0f;
            return .30f*Mathf.Min(Integrity(oilTurbines[0])*Integrity(oilShafts[0]),Integrity(oilTurbines[2])*Integrity(oilShafts[2]));
        }
    }

    private void BuildBismarckPlant(Material iron,Material dark,Material accent)
    {
        float q=hull.WorldScale, floor=hull.Floor, deck=hull.Definition.WeatherDeck;
        oilStates=new NavalSteamState[12];
        oilBoilerPositions=new Vector3[oilStates.Length];
        smokeMaterial=new Material(Shader.Find("Unlit/Color"));smokeMaterial.color=new Color(.20f,.22f,.24f);
        steamMaterial=new Material(Shader.Find("Unlit/Color"));steamMaterial.color=Color.white;
        smoke=gameObject.AddComponent<NavalSmokeBatch>();
        var jets=new GameObject("White oil-plant steam");jets.transform.SetParent(transform,false);
        steamClouds=jets.AddComponent<NavalSmokeBatch>();
        hull.Watertight=gameObject.AddComponent<NavalWatertightBulkheads>();
        hull.Watertight.Initialize(hull,iron);

        for(int side=0;side<2;side++)
        {
            float x=(side==0?-9f:9f)/q;
            var generator=new List<NavalHullVoxel>();
            OilBox(generator,new Vector3(side==0?-.72f:.72f,floor+1f/q,(side==0?49f:-57f)/q),new Vector3(2f,2f,3.8f),dark);
            bismarckGenerators[side]=new NavalRepairableMechanism(hull,generator,false,false,"Распределительный щит "+(side+1));
            bismarckGenerators[side].RepairPoint=new Vector3(x,floor,(side==0?45.8f:-60.2f)/q);
            var tank=new List<NavalHullVoxel>();var feed=new List<NavalHullVoxel>();
            oilFuelTanks.Add(tank);oilFeeds.Add(feed);
            OilBox(tank,new Vector3(x,floor-.60f/q,34f/q),new Vector3(3.2f,1.05f,16f),iron);
            Pipe(feed,new Vector3(x,floor-.55f/q,47f/q),new Vector3(x,floor-.55f/q,-15f/q),.24f/q,accent);
            new NavalRepairableMechanism(hull,tank,false,false,"Топливная цистерна "+(side+1));
            new NavalRepairableMechanism(hull,feed,false,false,"Топливная линия "+(side+1),true);
        }

        float stackZ=NavalBismarckLayout.FunnelZ;
        var stack=new List<NavalHullVoxel>();oilStacks.Add(stack);
        foreach(int side in new[]{-1,1})
        {
            OilBox(stack,new Vector3(side*2.7f/q,deck+NavalBismarckLayout.FunnelHeight*.5f/q,stackZ),new Vector3(.60f,NavalBismarckLayout.FunnelHeight,8.2f),iron);
            OilBox(stack,new Vector3(0,deck+NavalBismarckLayout.FunnelHeight*.5f/q,stackZ+side*3.8f/q),new Vector3(5.4f,NavalBismarckLayout.FunnelHeight,.60f),iron);
        }
        OilBox(stack,new Vector3(0,deck+1.85f,stackZ),new Vector3(5.4f,.42f,7.6f),dark);
        foreach(int side in new[]{-1,1})
            OilBox(stack,new Vector3(side*1.6f/q,(floor+deck)*.5f,stackZ),new Vector3(.60f,(deck-floor)*q,3.8f),dark);
        FunnelMouth(0,stackZ,deck+NavalBismarckLayout.FunnelHeight/q,6f/q,8.2f/q,dark,.31f);
        for(int i=0;i<oilStates.Length;i++)
        {
            int branch=i/4, fore=i%4;
            float x=(branch-1)*3.1f/q,z=(fore<2?26f:7f)/q+(fore%2==0?-.47f:.47f);
            var point=new Vector3(x,floor+1.15f/q,z);
            oilBoilerPositions[i]=point;oilStates[i]=new NavalSteamState();
            var cells=new List<NavalHullVoxel>();oilBoilers.Add(cells);
            OilBox(cells,point,new Vector3(2.7f,2.3f,3.7f),iron);
            OilBox(cells,point+Vector3.up*1.25f/q,new Vector3(1.7f,.45f,3.3f),accent);
            boiler.AddRange(cells);
            Vector3 overhead=new Vector3(x,floor+4.4f/q,z);
            Pipe(stack,point+Vector3.up*1.3f/q,overhead,.4f/q,dark);
            Pipe(stack,overhead,new Vector3(0,overhead.y,stackZ),.52f/q,dark);
            new NavalRepairableMechanism(hull,cells,false,false,"Нефтяной котёл "+(i+1));
        }
        funnel.AddRange(stack);
        new NavalRepairableMechanism(hull,stack,false,false,"Общий дымоход");
        for(int branch=0;branch<3;branch++)
        {
            float x=(branch-1)*4.0f/q,z=(branch==1?-33f:-19f)/q;
            var turbine=new List<NavalHullVoxel>();oilTurbines.Add(turbine);
            OilBox(turbine,new Vector3(x,floor+1.05f/q,z),new Vector3(3.15f,2.1f,10f),iron);
            OilBox(turbine,new Vector3(x,floor+1.20f/q,z-5.3f/q),new Vector3(2.1f,2.2f,1.4f),accent);
            engine.AddRange(turbine);
            new NavalRepairableMechanism(hull,turbine,false,false,"Турбинная группа "+(branch+1));
            var shaft=new List<NavalHullVoxel>();oilShafts.Add(shaft);
            Vector3 exit=NavalBismarckLayout.PropellerCentre(branch),bearing=new Vector3(x,floor-.55f/q,z);
            Pipe(shaft,new Vector3(x,floor+.55f/q,z-.95f),bearing,.36f/q,iron);
            Vector3 outerBearing=new Vector3(exit.x,exit.y,exit.z+6.6f/q);
            Pipe(shaft,bearing,outerBearing,.38f/q,iron);
            Pipe(shaft,outerBearing,exit,.38f/q,iron);
            oilDriveLines.Add(new List<NavalHullVoxel>(shaft));
            OilBox(shaft,exit,new Vector3(1.05f,1.05f,1.2f),accent);
            for(int blade=0;blade<4;blade++)
            {
                Quaternion rotation=Quaternion.Euler(0f,0f,26f+blade*90f);
                Vector3 centre=exit+rotation*Vector3.up*(1.12f/q);
                var cell=hull.AddVoxel(hull.Root,accent,centre,new Vector3(.78f,1.90f,.32f)/q,false,true);
                cell.transform.localRotation=rotation;cell.Metallic=true;cell.RepairableEquipment=true;shaft.Add(cell);
            }
            new NavalRepairableMechanism(hull,shaft,false,false,"Гребной вал "+(branch+1),false,false,false);
        }
        Pipe(propulsionMain,new Vector3(-3.3f/q,floor+4.7f/q,34f/q),new Vector3(-3.3f/q,floor+4.7f/q,-35f/q),.28f/q,accent);
        Pipe(pumpMain,new Vector3(3.3f/q,floor+4.7f/q,34f/q),new Vector3(3.3f/q,floor+4.7f/q,-35f/q),.28f/q,accent);
        Pipe(auxiliaryMain,new Vector3(0,floor+4.9f/q,42f/q),new Vector3(0,floor+4.9f/q,-49f/q),.26f/q,accent);
        BuildOilValves(accent);
        new NavalRepairableMechanism(hull,propulsionMain,false,false,"Левая паровая магистраль",true);
        new NavalRepairableMechanism(hull,pumpMain,false,false,"Правая паровая магистраль",true);
        new NavalRepairableMechanism(hull,auxiliaryMain,false,false,"Вспомогательная магистраль",true);
    }

    private int OilStackForBoiler(int index)
    {return hull.Definition.Bismarck?0:NavalOilStackLayout.ForBoiler(index);}
}
