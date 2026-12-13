using UnityEngine;
// Built before fire indexing, attachment graph and render/collider batching.
public sealed class NavalFurnishings : MonoBehaviour
{
 private Material rope,canvas,glow;
 private Material[] bismarckPalette;
 private static Material Tint(Color color){var material=new Material(Shader.Find("Unlit/Color"));material.color=color;return material;}
 public void Initialize(NavalHull hull,Material wood,Material trim,Material iron)
 {
  if(hull.Definition.Destroyer)return; // fittings supplied by the independent central layout
  rope=Tint(new Color(.57f,.44f,.25f));canvas=Tint(new Color(.72f,.67f,.54f));glow=Tint(new Color(.92f,.58f,.21f));
  hull.RegisterFireMaterial(wood);hull.RegisterFireMaterial(trim);hull.RegisterFireMaterial(rope);hull.RegisterFireMaterial(canvas);
  var palette=new Material[]{wood,trim,iron,rope,canvas,glow};
  if(hull.Definition.Bismarck)
  {
   bismarckPalette=new[]{
    Tint(new Color(.65f,.43f,.25f)),Tint(new Color(.82f,.62f,.36f)),
    Tint(new Color(.44f,.53f,.56f)),Tint(new Color(.34f,.45f,.34f)),
    Tint(new Color(.82f,.80f,.68f)),Tint(new Color(.94f,.72f,.39f))
   };
   palette=bismarckPalette;
  }
  int first=hull.Voxels.Count;
  foreach(var box in NavalFurnishingLayout.Build(hull.Definition)){
   if(hull.Cargo!=null&&(box.Item.Contains("cask")||box.Item.Contains("Cask")||box.Item.Contains("Cargo crate")||box.Item=="Lashed cargo crate"))continue;
   if(hull.Definition.Bismarck)
   {
    var cell=hull.AddVoxel(hull.Root,palette[box.Palette],new Vector3(box.X,box.Y,box.Z),
        new Vector3(box.Width,box.Height,box.Depth),false,false);
    cell.gameObject.name="NavalPrototype_"+box.Item;
    cell.BulkheadFurnishing=true;cell.SetNonPhysicalDecoration(true);cell.Metallic=true;cell.Flammable=false;
    continue;
   }
   int begin=hull.Voxels.Count;
   hull.AddDecorationBox(hull.Root,palette[box.Palette],new Vector3(box.X,box.Y,box.Z),new Vector3(box.Width,box.Height,box.Depth),true);
   for(int i=begin;i<hull.Voxels.Count;i++)hull.Voxels[i].gameObject.name="NavalPrototype_"+box.Item;
  }
  Debug.Log("[NavalPrototype] Ship furnishings: "+hull.Definition.Name+" | "+(hull.Voxels.Count-first)+" damageable cells; shared static batching.");
 }
 private void OnDestroy()
 {
  if(rope!=null)Destroy(rope);if(canvas!=null)Destroy(canvas);if(glow!=null)Destroy(glow);
  if(bismarckPalette!=null)foreach(var paint in bismarckPalette)Destroy(paint);
 }
}
