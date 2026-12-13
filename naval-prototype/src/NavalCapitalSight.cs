using UnityEngine;
[DefaultExecutionOrder(710)]
public sealed class NavalCapitalSight:MonoBehaviour
{
    internal NavalStations Stations;private Camera sight;private Transform sightParent;private Vector3 position;private Quaternion rotation;private float clip;
    private readonly System.Collections.Generic.Dictionary<Renderer,bool> hidden=new System.Collections.Generic.Dictionary<Renderer,bool>();
    private void LateUpdate(){Vector3 point;Quaternion aim;var world=NavalTestWorld.Active;
        if(Stations==null||world==null||world.Spectating||world.PhotoModeActive||world.ShipMenuOpen||!world.SimulationActive||!Stations.ArtillerySight(out point,out aim)){Restore();return;}
        var view=world.ViewCamera;if(view==null){Restore();return;}
        if(sight!=view){Restore();sight=view;sightParent=view.transform.parent;position=view.transform.localPosition;rotation=view.transform.localRotation;clip=view.nearClipPlane;}
        if(hidden.Count==0)foreach(var renderer in Stations.ArtilleryOperator.GetComponentsInChildren<Renderer>(true))hidden[renderer]=renderer.forceRenderingOff;
        foreach(var part in hidden)if(part.Key!=null)part.Key.forceRenderingOff=true;
        sight.transform.SetPositionAndRotation(point,aim);sight.nearClipPlane=.05f;
    }
    private void Restore(){foreach(var part in hidden)if(part.Key!=null)part.Key.forceRenderingOff=part.Value;hidden.Clear();if(sight==null)return;
        if(sight.transform.parent==sightParent){sight.transform.localPosition=position;sight.transform.localRotation=rotation;}
        sight.nearClipPlane=clip;sight=null;sightParent=null;}
    private void OnDisable(){Restore();}private void OnDestroy(){Restore();}
}
