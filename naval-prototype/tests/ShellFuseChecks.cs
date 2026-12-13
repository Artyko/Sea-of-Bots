using System;
class ShellFuseChecks {
 static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
 static void Main(){
  foreach(bool main in new[]{false,true})foreach(bool prior in new[]{false,true}){
   Check(!NavalShellFuse.Arms(main,NavalPenetrationMaterial.Wood,10,prior),"Wood never arms");
   Check(!NavalShellFuse.Arms(main,NavalPenetrationMaterial.Armor,0,prior),"No perforation, no fuze");
   Check(NavalShellFuse.Arms(main,NavalPenetrationMaterial.Armor,1,prior),"Armour arms all AP");
  }
  foreach(var material in new[]{NavalPenetrationMaterial.Iron,NavalPenetrationMaterial.Machinery}){
   Check(NavalShellFuse.Arms(false,material,1,false),"Small AP arms on first metal");
   Check(!NavalShellFuse.Arms(true,material,1,false),"Main AP crosses first metal");
   Check(NavalShellFuse.Arms(true,material,1,true),"Main AP arms on next metal or mechanism");
  }
  Check(!NavalShellFuse.SeparateMetal(.1f,2,false),"Coplanar seam cannot count twice");
  Check(!NavalShellFuse.SeparateMetal(.8f,.8f,true),"One curved shell plate cannot count twice");
  Check(NavalShellFuse.SeparateMetal(.8f,.8f,false),"Real internal mechanism counts");
  Check(NavalShellFuse.SeparateMetal(2,2,true),"Next shell plate counts");
  Check(NavalShellFuse.SeparateMetal(.10f,1.4f,false,true),"A transverse internal floor is distinct from the first side plate");
  Check(!NavalShellFuse.SeparateMetal(.10f,1.4f,true,true),"Curved exterior plating cannot use the internal-face exception");
  Check(!NavalShellFuse.SeparateMetal(.10f,.3f,false,true),"Overlapping edge faces are not two obstacles");
  Check(NavalAirBombFuse.IsEntrySeam(true,true,.1f,.8f),"Bomb ignores adjacent cells of its entry plate");
  Check(!NavalAirBombFuse.IsEntrySeam(true,true,.45f,.8f),"A distinct layer close behind the entry can burst the bomb");
  Check(!NavalAirBombFuse.IsEntrySeam(false,true,.1f,.8f),"Armor inside a ship cannot mask the next outer shell contact");
  Check(!NavalAirBombFuse.IsEntrySeam(true,false,.1f,.3f),"Decks and internal barriers stay valid fuse obstructions");
  Check(NavalAirBombFuse.IsContinuedRoofPenetration(true,.06f,.12f),"Logged 500 kg bomb can continue through the same turret roof");
  Check(!NavalAirBombFuse.IsContinuedRoofPenetration(false,.06f,.12f),"A separate turret mechanism still detonates an armed bomb");
  Check(!NavalAirBombFuse.IsContinuedRoofPenetration(true,1.8f,2f),"A later contact outside the roof thickness is a new obstruction");
  var bomb=new NavalAirBombFuse();
  var woodenEquipment=NavalShellFuse.ContactMaterial(false,false,true);
  Check(!bomb.TryArm(woodenEquipment,5,false,0)&&!bomb.TryArm(woodenEquipment,5,true,1),
        "Wooden deck and mechanisms never arm a bomb even after metal contact");
  Check(!bomb.TryArm(NavalPenetrationMaterial.Iron,5,false,2)&&!bomb.Expired(10),"One metal plate leaves the bomb unarmed");
  Check(bomb.TryArm(NavalPenetrationMaterial.Machinery,5,true,2.5f),"Distinct second metal arms the bomb");
  Check(!bomb.Expired(4.49f)&&bomb.Expired(4.5f)&&bomb.LimitStep(4.25f,1f)==.25f,"A bomb gets exactly the shared two-second fuse");
  Check(!bomb.TryArm(NavalPenetrationMaterial.Armor,5,true,4f)&&bomb.Expired(4.5f),"An armed bomb cannot reset the countdown");
  var againstArmor=new NavalAirBombFuse();
  Check(!againstArmor.TryArm(NavalPenetrationMaterial.Armor,0,false,2f),"Armor must be perforated");
  Check(againstArmor.TryArm(NavalPenetrationMaterial.Armor,1,false,3f)&&againstArmor.Expired(5f),"Armor alone arms on perforation");
  Check(NavalShellFuse.FlightAt(true,1.99f,2f,1f,true)==NavalShellFuse.Flight.Waiting,
        "Water drag and nominal projectile expiry cannot discard a stopped, armed shell");
  Check(NavalShellFuse.FlightAt(true,2f,2f,1f,true)==NavalShellFuse.Flight.Detonate,
        "An armed shell detonates after stopping underwater");
  Check(NavalShellFuse.FlightAt(true,2f,2f,8f,false)==NavalShellFuse.Flight.Detonate,
        "The timer also detonates a shell still in flight");
  Check(NavalShellFuse.FlightAt(false,2f,0f,2f,false)==NavalShellFuse.Flight.Expired,
        "An unarmed shell still expires without detonating");
  Console.WriteLine("PASS: AP shell and bomb arming, plate seams, and fuse timing including after a shell stops underwater.");
 }
}
