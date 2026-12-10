using System;
using System.Collections;
using System.Collections.Generic;

// 仅用于编译期语法检查的 KSP/Unity 最小桩，不参与实际发布。
namespace UnityEngine
{
    public class MonoBehaviour { }
    public static class Time { public static float realtimeSinceStartup; }
}

public class KSPAddon : Attribute
{
    public enum Startup { Flight, SpaceCentre, EditorAny }
    public KSPAddon(Startup startup, bool once) { }
}
public class ProtoCrewMember { public string name; }
public class PartInfo { public string name; }
public class PartModule { }
public class PartModuleList : IEnumerable<PartModule>
{
    public IEnumerator<PartModule> GetEnumerator() { yield break; }
    IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
}
public class Part
{
    public Vessel vessel;
    public PartInfo partInfo;
    public string name;
    public PartModuleList Modules = new PartModuleList();
}
public class Vessel
{
    public Guid id;
    public string vesselName;
    public List<Part> parts = new List<Part>();
    public List<ProtoCrewMember> GetVesselCrew() { return new List<ProtoCrewMember>(); }
}
public static class FlightGlobals { public static Vessel ActiveVessel; }
public static class HighLogic { public static bool LoadedSceneIsFlight; }
public class EventData<T>
{
    public void Add(Action<T> action) { }
    public void Remove(Action<T> action) { }
}
public static class GameEvents
{
    public static EventData<Part> onPartDie = new EventData<Part>();
    public static EventData<Vessel> onVesselDestroy = new EventData<Vessel>();
}
