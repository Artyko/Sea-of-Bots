using System;
using UnityEngine;

public partial class NavalTestWorld
{
    internal const int BismarckTrialDestroyers=3,BismarckTrialWaves=8,BismarckTrialWavesPerAttack=2;
    public bool BismarckTrial {get{return NavalSessionSettings.BismarckTrial;}}
    public bool FleetBattle {get{return ConvoyMission||BismarckTrial;}}
    internal bool BismarckTrialComplete {get{return hull!=null&&(hull.Sunk||TrialVictory(BismarckDestroyersRemaining));}}
    private int BismarckDestroyersRemaining
    {
        get{int count=0;foreach(var ship in convoyFleet)if(ship!=null&&!ship.Hull.Sunk)count++;return count;}
    }
    private bool TrialVictory(int remaining)
    {return convoyFleet.Count==BismarckTrialDestroyers&&remaining==0&&AirRaid!=null&&AirRaid.Completed;}

    internal static Vector3 BismarckTrialSpawnOffset(int index)
    {return new Vector3((index-1)*380f,0f,index==1?1390f:1210f);}

    private void SpawnBismarckOpposition()
    {
        Vector3 fore=Vector3.ProjectOnPlane(boat.forward,Vector3.up).normalized;
        Vector3 right=Vector3.Cross(Vector3.up,fore);
        flagship=boat;
        for(int i=0;i<BismarckTrialDestroyers;i++)
        {
            Vector3 offset=BismarckTrialSpawnOffset(i);
            Vector3 position=new Vector3(boat.position.x,waterCenter.y,boat.position.z)+fore*offset.z+right*offset.x;
            GameObject root=new GameObject("Bismarck trials destroyer "+(i+1));
            root.transform.SetParent(transform,false);
            var ship=root.AddComponent<NavalEnemyShip>();
            try
            {
                ship.Initialize(player,boat,ocean,footOffset,NavalShipDefinition.Novik,false,position,-fore,true);
                ship.Boat.name="EnemyNovik "+(i+1);
                convoyFleet.Add(ship);
                missionSlots.Add(ship.Boat,4+i);
            }
            catch(Exception error)
            {
                Debug.LogError("[NavalPrototype] Bismarck trial destroyer "+(i+1)+": "+error);
                Destroy(root);
            }
        }
        UpdateBismarckOpponent();
        Debug.Log("[NavalPrototype] Bismarck trials: destroyers="+convoyFleet.Count+" air_waves="+BismarckTrialWaves+
            " air_waves_per_attack="+BismarckTrialWavesPerAttack);
    }

    private void UpdateBismarckOpponent()
    {
        Transform target=ConvoyTarget(boat,true);
        enemy=null;
        foreach(var ship in convoyFleet)if(ship!=null&&ship.Boat==target){enemy=ship;break;}
    }

    private void ToggleBismarckOpposition()
    {
        if(convoyFleet.Count==0){SpawnBismarckOpposition();return;}
        foreach(var ship in convoyFleet)if(ship!=null)
        {
            missionSlots.Remove(ship.Boat);
            convoyEngagementTargets.Remove(ship.Boat);
            Destroy(ship.gameObject);
        }
        convoyEngagementTargets.Remove(boat);
        convoyFleet.Clear();enemy=null;
    }

    private void DrawBismarckTrial()
    {
        int remaining=BismarckDestroyersRemaining;
        string title=hull.Sunk?"«Бисмарк» потоплен":TrialVictory(remaining)?"Испытание пройдено":"Испытание «Бисмарка»";
        float width=Mathf.Min(440f,Screen.width-40f);
        GUI.Box(new Rect((Screen.width-width)*.5f,22f,width,39f),title+"  ·  Эсминцы "+remaining+"/"+BismarckTrialDestroyers+"  ·  F5 — заново");
        if(AirRaid!=null)AirRaid.Draw();
    }
}
