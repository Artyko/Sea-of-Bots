using System;
using UnityEngine;
public static class NavalAircraftCrashMath{
 public static Vector3 FlightVelocity(Vector3 course,Vector3 fallback,float speed){
  float magnitude=(float)Math.Sqrt(course.x*course.x+course.y*course.y+course.z*course.z);
  float y=magnitude>.0001f?course.y/magnitude:0f;y=Math.Max(-.819152f,Math.Min(.5f,y));
  float x=course.x,z=course.z,flat=(float)Math.Sqrt(x*x+z*z);
  if(flat<.0001f){x=fallback.x;z=fallback.z;flat=(float)Math.Sqrt(x*x+z*z);}
  if(flat<.0001f){x=0;z=1;flat=1;}
  float planar=(float)Math.Sqrt(1-y*y)*speed/flat;
  return new Vector3(x*planar,y*speed,z*planar);
 }

    // A disabled aircraft coasts and curves down. A swept step uses the full
    // displacement so low frame rates cannot skip the impact.
    public static Vector3 StartCrash(Vector3 flightVelocity, Vector3 course, Vector3 fallback, float speed)
    {
        if (flightVelocity.x * flightVelocity.x + flightVelocity.z * flightVelocity.z > 1f)
            return flightVelocity;
        return FlightVelocity(course, fallback, speed);
    }

    public static Vector3 CrashStep(ref Vector3 velocity, float dt)
    {
        const double horizontalDrag = .065;
        const float gravity = 6.5f;
        dt = Math.Max(0f, dt);
        double retention = Math.Exp(-horizontalDrag * dt);
        float horizontalTime = (float)((1d - retention) / horizontalDrag);
        var displacement = new Vector3(velocity.x * horizontalTime,
            velocity.y * dt - .5f * gravity * dt * dt, velocity.z * horizontalTime);
        velocity = new Vector3(velocity.x * (float)retention, velocity.y - gravity * dt, velocity.z * (float)retention);
        return displacement;
    }
}
