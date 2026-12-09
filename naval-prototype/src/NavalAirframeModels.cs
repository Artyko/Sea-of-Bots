using UnityEngine;

public sealed partial class NavalAirRaid
{
    private sealed class PlaneEngine
    {
        public PlanePart Cowling;
        public Transform Propeller;
    }

    private void AddEngine(Aircraft plane, Vector3 centre, Vector3 size, float propellerSpan)
    {
        Part(plane.Body, "Engine cowling", centre, size, metal);
        var hub = new GameObject("Propeller hub").transform;
        hub.SetParent(plane.Body, false);
        hub.localPosition = centre + Vector3.forward * (size.z * .5f + .12f);
        Part(hub, "Propeller blades", Vector3.zero, new Vector3(.23f, propellerSpan, .16f), canvas);
        Part(hub, "Propeller boss", Vector3.zero, new Vector3(.52f, .52f, .35f), metal);
        PlanePart engine = buildingParts[buildingParts.Count - 1];
        plane.Engines.Add(new PlaneEngine { Cowling = engine, Propeller = hub });
    }

    private void BuildMonoplane(Aircraft plane)
    {
        Transform body = plane.Body;
        bool bomber = plane.Type == NavalAircraftType.Bomber;
        float halfSpan = bomber ? 13.2f : 8.8f;
        float rootChord = bomber ? 4.3f : 3.3f;
        float shoulder = bomber ? 2.1f : 1.72f;
        float belly = bomber ? 2.0f : 1.55f;
        float fuselageLength = bomber ? 9.0f : 6.4f;
        Part(body, "Forward fuselage", new Vector3(0, 0, .6f),
            new Vector3(shoulder, belly, fuselageLength), frame);
        Part(body, "Stepped nose", new Vector3(0, .12f, .6f + fuselageLength*.50f),
            new Vector3(shoulder*.79f, belly*.72f, bomber ? 2.0f : 1.35f), canvas);
        Part(body, "Tapered rear fuselage", new Vector3(0, .05f, -fuselageLength*.73f),
            new Vector3(shoulder*.62f, belly*.63f, fuselageLength*.69f), frame,NavalAircraftPartKind.TailStructure);
        Part(body, "Rear fuselage tip", new Vector3(0, .20f, -fuselageLength*1.12f),
            new Vector3(shoulder*.42f, belly*.48f, fuselageLength*.3f), frame,NavalAircraftPartKind.TailStructure);
        float pilotY = belly*.5f;
        float pilotZ = bomber ? 2.55f : 1.65f;
        Part(body, "Pilot", new Vector3(0, pilotY+.21f, pilotZ),
            new Vector3(.65f, .46f, .64f), metal);
        Part(body, "Glazing frame", new Vector3(0, pilotY+.10f, pilotZ+.49f),
            new Vector3(shoulder*.66f, .26f, .43f), canvas);
        Part(body, "Tailplane", new Vector3(0, .25f, -fuselageLength*1.14f),
            new Vector3(bomber ? 8f : 5.7f, .22f, 1.72f), canvas,NavalAircraftPartKind.Tailplane);
        if (!bomber)
            Part(body, "Central tail fin", new Vector3(0, 1.10f, -fuselageLength*1.13f),
                new Vector3(.25f, 1.75f, 1.36f), marking,NavalAircraftPartKind.TailFin);

        for (int side = -1; side <= 1; side += 2)
        {
            if (bomber)
                Part(body, "Twin tail fin", new Vector3(side*3.1f, 1.13f, -fuselageLength*1.13f),
                    new Vector3(.28f, 1.85f, 1.44f), marking,NavalAircraftPartKind.TailFin);
            int panels = bomber ? 12 : 9;
            float segment = halfSpan/panels;
            for (int panel = 0; panel < panels; panel++)
            {
                float taper = panel/(float)(panels-1);
                float chord = Mathf.Lerp(rootChord, rootChord*.45f, taper);
                float x = side*(panel+.5f)*segment;
                for (int strip = 0; strip < 2; strip++)
                    Part(body, "Monoplane wing panel", new Vector3(x, -.22f+.12f*taper,
                        .55f-.88f*taper+(strip==0 ? -.25f : .25f)*chord),
                        new Vector3(segment, .36f, chord*.50f), strip==0 ? canvas : metal);
            }
            Part(body, "Wing underside marking", new Vector3(side*halfSpan*.83f, -.34f, -.15f),
                new Vector3(1.05f, .046f, 1.28f), marking);

            float size = bomber ? 1f : .82f;
            AddEngine(plane, new Vector3(side*(bomber ? 3.55f : 3.6f), -.10f, 2.20f),
                new Vector3(1.55f, 1.48f, 3.1f)*size, bomber ? 3.6f : 3.15f);
            if (bomber)
                AddEngine(plane, new Vector3(side*8.15f, -.05f, 1.48f),
                    new Vector3(1.45f, 1.36f, 2.85f), 3.4f);
        }
    }
}
