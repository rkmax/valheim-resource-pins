using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ResourcePins;

/// <summary>
/// Shares the explored map with other players who have the mod, over one routed RPC (<see cref="MapWire"/>, its own protocol).
/// Walked pixels arrive as explored, seen ones as "explored by others". Each player sends only pixels new to its own map,
/// gathered into a delta every few seconds.
///
/// Joining: a player sends its full map to everyone, asking back. Every player and a dedicated server with the mod
/// (<see cref="ServerMap"/>) merge it and reply Here, the server saying it is the server. After a short wait the joiner
/// asks one of them for its full map: the server if it replied, else the lowest session id. The joiner picks, so the
/// others need not agree on who is online. A player that is still joining itself does not reply.
/// </summary>
internal static class MapSync
{
    private const string Method = "ResourcePins_Map";
    private const float DeltaInterval = 2f;
    private const float AnswerWait = 3f;
    private const int ApplyChangesPerFrame = 20000;
    private const int ApplyVisitsPerFrame = 500000;
    private const float ApplyFogInterval = 0.25f;

    private static readonly List<int> _walked = new();
    private static readonly List<int> _seen = new();
    private static readonly Queue<(bool Walked, MapRun Run)> _incoming = new();
    private static readonly List<(long Peer, bool Server)> _offers = new();
    private static readonly HashSet<long> _mismatched = new();
    private static Minimap _minimap;
    private static int _incomingDone;
    private static bool _greeted, _requested, _settled, _fogDirty, _applying;
    private static float _answerAt, _nextDelta, _nextFog;

    private static bool Enabled => Plugin.MapSync.Value && !Game.m_noMap;

    internal static void OnSettingChanged()
    {
        Restart();
        _incoming.Clear();
        _incomingDone = 0;
    }

    private static void Restart()
    {
        _greeted = _requested = _settled = false;
        _offers.Clear();
        _walked.Clear();
        _seen.Clear();
    }

    [HarmonyPatch(typeof(ZNet), "Awake")]
    private static class Register
    {
        private static void Postfix()
        {
            _minimap = null;
            OnSettingChanged();
            _mismatched.Clear();
            ZRoutedRpc.instance?.Register<ZPackage>(Method, OnMessage);
        }
    }

    /// <summary>The character's map is loaded: from now on it can take others' pixels and send its own.</summary>
    [HarmonyPatch(typeof(Minimap), "LoadMapData")]
    private static class LoadMapData
    {
        private static void Postfix(Minimap __instance)
        {
            _minimap = __instance;
            OnSettingChanged();
        }
    }

    /// <summary>Every pixel newly explored by walking, by the game's exploring or by <see cref="MapVision"/>.</summary>
    [HarmonyPatch(typeof(Minimap), "Explore", typeof(int), typeof(int))]
    private static class Explore
    {
        private static void Postfix(Minimap __instance, int x, int y, bool __result)
        {
            if (__result && !_applying && _greeted && __instance == _minimap)
                _walked.Add(y * __instance.m_textureSize + x);
        }
    }

    internal static void RecordSeen(int index)
    {
        if (_greeted)
            _seen.Add(index);
    }

    /// <summary>Every frame on players' games: applies what arrived, joins once, and sends deltas.</summary>
    internal static void Tick()
    {
        if (_minimap == null || ZRoutedRpc.instance == null || ZNet.World == null || ServerMap.Active)
            return;
        ApplyIncoming();
        if (!Enabled || Player.m_localPlayer == null)
            return;
        if (!_greeted)
        {
            _greeted = true;
            int parts = Send(ZRoutedRpc.Everybody, MapKind.Full, askBack: true, MapRuns.FromBits(MapVision.Explored(_minimap)),
                MapRuns.FromBits(MapVision.ExploredOthers(_minimap), MapVision.Explored(_minimap)));
            _answerAt = Time.time + AnswerWait + parts * Time.deltaTime;
            _nextDelta = Time.time + DeltaInterval;
            return;
        }
        if (!_requested && Time.time >= _answerAt)
        {
            _settled = true;
            if (_offers.Count > 0)
            {
                _requested = true;
                long pick = Pick();
                Send(pick, MapKind.Request, askBack: false, new List<MapRun>(), new List<MapRun>());
                PinLog.Sync("map", $"asked {pick} for its map ({_offers.Count} offers)");
            }
        }
        if (Time.time >= _nextDelta)
        {
            _nextDelta = Time.time + DeltaInterval;
            if (_walked.Count > 0 || _seen.Count > 0)
            {
                _walked.Sort();
                _seen.Sort();
                Send(ZRoutedRpc.Everybody, MapKind.Delta, askBack: false, MapRuns.FromSorted(_walked), MapRuns.FromSorted(_seen));
                _walked.Clear();
                _seen.Clear();
            }
        }
    }

    /// <summary>The dedicated server if it offered, else the lowest session id.</summary>
    private static long Pick()
    {
        long pick = 0;
        bool server = false;
        foreach ((long peer, bool isServer) in _offers)
            if (pick == 0 || (isServer && !server) || (isServer == server && peer < pick))
                (pick, server) = (peer, isServer);
        return pick;
    }

    private static void OnMessage(long sender, ZPackage pkg)
    {
        if (sender == ZDOMan.GetSessionID() || ZNet.World == null || !Plugin.MapSync.Value)
            return;
        try
        {
            if (!MapWire.TryRead(pkg.GetArray(), ZNet.World.m_uid, out int protocol, out MapMessage m))
            {
                if (protocol != MapWire.Protocol && _mismatched.Add(sender))
                    Plugin.Log.LogWarning($"Ignored the map from {sender}: it sends ResourcePins map protocol {protocol}, this version " +
                                          $"speaks {MapWire.Protocol}. Every player and the server need a version on the same protocol.");
                return;
            }
            if (ServerMap.Active)
                OnServer(sender, m);
            else
                OnPlayer(sender, m);
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"Ignored a map message from {sender}: {e.Message}");
        }
    }

    private static void OnServer(long sender, MapMessage m)
    {
        switch (m.Kind)
        {
            case MapKind.Full:
            case MapKind.Delta:
                ServerMap.Merge(m);
                if (m.AskBack)
                    Send(sender, MapKind.Here, askBack: false, new List<MapRun>(), new List<MapRun>(), ServerMap.Size);
                break;
            case MapKind.Request:
                if (ServerMap.Snapshot(out int size, out List<MapRun> walked, out List<MapRun> seen))
                    Send(sender, MapKind.Full, askBack: false, walked, seen, size);
                break;
        }
    }

    private static void OnPlayer(long sender, MapMessage m)
    {
        if (_minimap == null || Game.m_noMap)
            return;
        if (m.Size != _minimap.m_textureSize)
        {
            if (_mismatched.Add(sender))
                Plugin.Log.LogWarning($"Ignored the map from {sender}: its map is {m.Size} pixels wide, this one {_minimap.m_textureSize}.");
            return;
        }
        switch (m.Kind)
        {
            case MapKind.Full:
            case MapKind.Delta:
                foreach (MapRun run in m.Walked)
                    _incoming.Enqueue((true, run));
                foreach (MapRun run in m.Seen)
                    _incoming.Enqueue((false, run));
                if (m.AskBack && _settled)
                    Send(sender, MapKind.Here, askBack: false, new List<MapRun>(), new List<MapRun>());
                break;
            case MapKind.Here:
                if (!_requested)
                    _offers.Add((sender, m.FromServer));
                break;
            case MapKind.Request:
                if (_greeted)
                    Send(sender, MapKind.Full, askBack: false, MapRuns.FromBits(MapVision.Explored(_minimap)),
                        MapRuns.FromBits(MapVision.ExploredOthers(_minimap), MapVision.Explored(_minimap)));
                break;
        }
    }

    /// <summary>Received pixels go on the map a slice per frame, so a full map does not stall the game.</summary>
    private static void ApplyIncoming()
    {
        int changes = 0, visits = 0;
        if (_incoming.Count > 0)
        {
            BitArray explored = MapVision.Explored(_minimap), others = MapVision.ExploredOthers(_minimap);
            int size = _minimap.m_textureSize;
            _applying = true;
            try
            {
                while (_incoming.Count > 0 && changes < ApplyChangesPerFrame && visits < ApplyVisitsPerFrame)
                {
                    (bool walked, MapRun run) = _incoming.Peek();
                    int end = Math.Min(run.Start + run.Length, explored.Length);
                    int i = Math.Max(0, run.Start + _incomingDone);
                    for (; i < end && changes < ApplyChangesPerFrame && visits < ApplyVisitsPerFrame; i++, visits++)
                    {
                        if (explored[i] || (!walked && others[i]))
                            continue;
                        if (walked ? MapVision.Explore(_minimap, i % size, i / size) : MapVision.ExploreOthers(_minimap, i % size, i / size))
                            changes++;
                    }
                    if (i >= end)
                    {
                        _incoming.Dequeue();
                        _incomingDone = 0;
                    }
                    else
                        _incomingDone = i - run.Start;
                }
            }
            finally
            {
                _applying = false;
            }
        }
        _fogDirty |= changes > 0;
        if (_fogDirty && (_incoming.Count == 0 || Time.time >= _nextFog))
        {
            _fogDirty = false;
            _nextFog = Time.time + ApplyFogInterval;
            MapVision.FogTexture(_minimap).Apply();
        }
    }

    /// <summary>Queues the message in parts behind the pin messages, one per frame; returns the number of parts.</summary>
    private static int Send(long target, MapKind kind, bool askBack, List<MapRun> walked, List<MapRun> seen, int size = 0)
    {
        if (size == 0)
            size = _minimap != null ? _minimap.m_textureSize : 0;
        List<byte[]> parts = MapWire.WriteParts(ZNet.World.m_uid, kind, askBack, ServerMap.Active, size, walked, seen);
        foreach (byte[] part in parts)
            PinSync.Enqueue(target, Method, new ZPackage(part));
        if (kind is MapKind.Full or MapKind.Delta)
            PinLog.Sync("map", $"{kind} to {target}: {walked.Count} walked runs, {seen.Count} seen runs in {parts.Count} parts");
        return parts.Count;
    }
}
