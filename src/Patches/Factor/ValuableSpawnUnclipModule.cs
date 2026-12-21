// Adapted from Factor’s ModpackFixes 1.3.0 (ValuableSpawnUnclipModule).
#nullable enable annotations
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

using static SolidPatches.Core.ModCompatibility;

namespace SolidPatches.Patches.Factor;

internal static class ValuableSpawnUnclipModule
{
    private const float PostDepenetrationGraceSeconds = 2.5f;

    private const float SurfaceClearance = 0.015f;
    private static ConfigEntry<bool>? _enabled;
    private static ConfigEntry<bool>? _enableSpawnDepenetration;
    private static ConfigEntry<float>? _minPenetrationThreshold;
    private static ConfigEntry<float>? _maxLocalShiftDistance;
    private static ConfigEntry<bool>? _enableFirstGrabUnstuckGrace;
    private static ConfigEntry<float>? _firstGrabGraceSeconds;

    private static BaseUnityPlugin? _hostPlugin;

    private static readonly Queue<PhysGrabObject> PendingQueue = new Queue<PhysGrabObject>();

    private static readonly HashSet<int> ProcessedIds = new HashSet<int>();

    private static bool _drainRoutineRunning;

    private static readonly Collider[] OverlapBuffer = new Collider[48];

    private static readonly Collider[] RoomBuffer = new Collider[16];

    private static int _staticWorldMask = -1;

    private static int _roomVolumeMask = -1;
    private static readonly AccessTools.FieldRef<PhysGrabObject, PhysGrabObjectImpactDetector>? ImpactDetectorRef = TryFieldRef<PhysGrabObject, PhysGrabObjectImpactDetector>("impactDetector");
    private static readonly AccessTools.FieldRef<PhysGrabObject, bool>? HasNeverBeenGrabbedRef = TryFieldRef<PhysGrabObject, bool>("hasNeverBeenGrabbed");
    private static readonly AccessTools.FieldRef<PhysGrabObject, bool>? IsPlayerRef = TryFieldRef<PhysGrabObject, bool>("isPlayer");

    internal static void Init(ConfigFile config, Harmony harmony, BaseUnityPlugin hostPlugin)
    {
        _hostPlugin = hostPlugin;
        _enabled = config.Bind("SpawnUnclipFix", "EnableSpawnUnclipFix", defaultValue: true, "Master switch for depenetrating level-spawned valuables/items out of walls/floors/ceilings and protecting stuck items on first grab.");
        _enableSpawnDepenetration = config.Bind("SpawnUnclipFix", "EnableSpawnDepenetration", defaultValue: true, "On host, check newly spawned level valuables/items after level generation settles and nudge/teleport embedded ones out of static geometry.");
        _minPenetrationThreshold = config.Bind("SpawnUnclipFix", "MinPenetrationThreshold", 0.025f, new ConfigDescription("Minimum static-geometry overlap depth (meters) treated as clipping (ignores small surface-resting contacts).", new AcceptableValueRange<float>(0.005f, 0.2f)));
        _maxLocalShiftDistance = config.Bind("SpawnUnclipFix", "MaxLocalShiftDistance", 1.25f, new ConfigDescription("Maximum distance (meters) direct iterative depenetration may shift an embedded item before falling back to local ring/LevelPoint search.", new AcceptableValueRange<float>(0.2f, 3f)));
        _enableFirstGrabUnstuckGrace = config.Bind("SpawnUnclipFix", "EnableFirstGrabUnstuckGrace", defaultValue: true, "On host, grant brief indestructibility/impact grace and a gentle nudge when a player first grabs a valuable still intersecting static geometry.");
        _firstGrabGraceSeconds = config.Bind("SpawnUnclipFix", "FirstGrabGraceSeconds", 2f, new ConfigDescription("Duration (seconds) of break/impact grace granted on first grab of an embedded item.", new AcceptableValueRange<float>(0f, 5f)));
        if (IsPlayerRef == null || HasNeverBeenGrabbedRef == null)
            throw new MissingFieldException("Missing player or first-grab state.");
        HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(ValuableSpawnUnclipModule), name);
        harmony.Patch(Require(typeof(ValuableDirector), "SpawnValuable", typeof(ValuableObject), false,
            typeof(PrefabRef), typeof(ValuableVolume)), postfix: Hook(nameof(SpawnValuablePostfix)));
        harmony.Patch(Require(typeof(PhysGrabObject), "Start", typeof(void), false),
            postfix: Hook(nameof(PhysGrabObjectStartPostfix)));
        harmony.Patch(Require(typeof(PhysGrabObject), "GrabStarted", typeof(void), false, typeof(PhysGrabber)),
            prefix: Hook(nameof(PhysGrabObjectGrabStartedPrefix)));
    }
    private static AccessTools.FieldRef<TTarget, TField>? TryFieldRef<TTarget, TField>(string fieldName) where TTarget : class
    {
        try
        {
            return AccessTools.FieldRefAccess<TTarget, TField>(fieldName);
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("[SpawnUnclipFix] Failed to bind " + typeof(TTarget).Name + "." + fieldName + ": " + ex.Message);
            return null;
        }
    }

    private static void EnsureMasks()
    {
        if (_staticWorldMask == -1)
        {
            _staticWorldMask = LayerMask.GetMask("Default", "StaticGrabObject");
        }
        if (_roomVolumeMask == -1)
        {
            _roomVolumeMask = LayerMask.GetMask("RoomVolume");
        }
    }

    private static bool ActiveLevel() => SemiFunc.IsMasterClientOrSingleplayer() &&
        !SemiFunc.MenuLevel() && !SemiFunc.RunIsLobby() && !SemiFunc.RunIsShop();

    private static void SpawnValuablePostfix(ValuableObject? __result)
    {
        if (__result) EnqueueForDepenetration(__result.GetComponent<PhysGrabObject>());
    }

    private static void PhysGrabObjectStartPostfix(PhysGrabObject __instance)
    {
        if (__instance && (__instance.GetComponent<ValuableObject>() || __instance.GetComponent<ItemAttributes>()))
            EnqueueForDepenetration(__instance);
    }

    private static void EnqueueForDepenetration(PhysGrabObject pgo)
    {
        if (!_enabled.Value || !_enableSpawnDepenetration.Value || !pgo || !ActiveLevel() ||
            IsPlayerRef(pgo) || pgo.GetComponent<PhysGrabCart>() || !_hostPlugin) return;
        if (ProcessedIds.Count > 4096) ProcessedIds.Clear();
        // Both spawn callbacks can see the same object before the queue drains.
        if (!ProcessedIds.Add(pgo.GetInstanceID())) return;
        PendingQueue.Enqueue(pgo);
        if (_drainRoutineRunning) return;
        _drainRoutineRunning = true;
        _hostPlugin.StartCoroutine(ProcessPendingQueueRoutine());
    }

    private static IEnumerator ProcessPendingQueueRoutine()
    {
        try
        {
            while (PendingQueue.Count > 0)
            {
                while (LevelGenerator.Instance != null && !LevelGenerator.Instance.Generated)
                {
                    yield return new WaitForSeconds(0.15f);
                }
                yield return new WaitForSeconds(0.35f);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                if (!_enabled.Value || !_enableSpawnDepenetration.Value || !ActiveLevel())
                {
                    PendingQueue.Clear();
                    break;
                }
                EnsureMasks();
                float minDepth = _minPenetrationThreshold?.Value ?? 0.025f;
                float maxShift = _maxLocalShiftDistance?.Value ?? 1.25f;
                int checkedItems = 0;
                int moved = 0;
                int fallbacks = 0;
                int count = PendingQueue.Count;
                for (int i = 0; i < count; i++)
                {
                    if (PendingQueue.Count == 0)
                    {
                        break;
                    }
                    PhysGrabObject physGrabObject = PendingQueue.Dequeue();
                    if (physGrabObject == null)
                    {
                        continue;
                    }
                    if (!physGrabObject.gameObject.activeInHierarchy || (physGrabObject.playerGrabbing != null && physGrabObject.playerGrabbing.Count > 0) || (HasNeverBeenGrabbedRef != null && !HasNeverBeenGrabbedRef(physGrabObject)))
                    {
                        continue;
                    }
                    checkedItems++;
                    if (TryUnclipSpawnedObject(physGrabObject, minDepth, maxShift, out var usedFallback))
                    {
                        moved++;
                        if (usedFallback)
                        {
                            fallbacks++;
                        }
                    }
                }
                if (moved > 0)
                {
                    string text = ((LevelGenerator.Instance && LevelGenerator.Instance.Level) ? LevelGenerator.Instance.Level.name : "UnknownLevel");
                    Plugin.Log.LogInfo($"[SpawnUnclipFix] Unclipped {moved}/{checkedItems} embedded item(s) in '{text}' (tight-space fallbacks={fallbacks}).");
                }
            }
        }
        finally
        {
            _drainRoutineRunning = false;
        }
    }

    private static bool TryUnclipSpawnedObject(PhysGrabObject pgo, float minDepth, float maxShift, out bool usedFallback)
    {
        usedFallback = false;
        List<Collider> list = CollectEligibleColliders(pgo);
        if (list.Count == 0)
        {
            return false;
        }
        if (!ComputeCombinedBounds(list, out var combined))
        {
            return false;
        }
        if (IsInProtectedRoom(combined.center, out List<RoomVolume> rooms))
        {
            return false;
        }
        if (!ComputeStaticPenetration(pgo, list, minDepth, out var totalPush, out var maxDepth, out var combinedBounds))
        {
            return false;
        }
        if (maxDepth < minDepth)
        {
            return false;
        }
        // Evaluate translated bounds and collider poses without moving the real rigidbody during the search.
        Vector3 offset = Vector3.zero;
        float depth = maxDepth;
        for (int i = 0; i < 6 && totalPush.sqrMagnitude >= 1E-06f; i++)
        {
            var candidate = Vector3.ClampMagnitude(offset + totalPush, maxShift);
            if (!IsInsideValidRoom(combined.center + candidate, rooms)) break;
            bool stuck = ComputeStaticPenetration(pgo, list, minDepth, out totalPush, out float nextDepth, out _, candidate);
            if (stuck && nextDepth >= depth - 0.002f) break;
            offset = candidate;
            depth = stuck ? nextDepth : 0f;
            if (!stuck) break;
        }

        if (depth >= minDepth)
        {
            if (!TryTightSpaceFallback(pgo, list, combined, rooms, minDepth, out offset)) return false;
            usedFallback = true;
        }
        if (offset.magnitude < 0.005f) return false;
        if (pgo.rb)
        {
            pgo.rb.linearVelocity = Vector3.zero;
            pgo.rb.angularVelocity = Vector3.zero;
        }
        pgo.Teleport(pgo.transform.position + offset, pgo.transform.rotation);
        GrantBreakGrace(pgo, PostDepenetrationGraceSeconds);
        Plugin.LogVerbose($"[SpawnUnclipFix] Unclipped '{pgo.name}' by {offset.magnitude:F2}m (initDepth={maxDepth:F3}m, fallback={usedFallback}).");
        return true;
    }

    private static bool TryTightSpaceFallback(PhysGrabObject pgo, List<Collider> colliders, Bounds bounds,
        List<RoomVolume> rooms, float minDepth, out Vector3 offset)
    {
        bool Clear(Vector3 delta) => IsInsideValidRoom(bounds.center + delta, rooms) &&
            !ComputeStaticPenetration(pgo, colliders, minDepth, out _, out _, out _, delta);

        foreach (float radius in new[] { 0.35f, 0.7f, 1.05f })
        foreach (float height in new[] { 0.05f, 0.25f })
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            offset = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            if (offset.magnitude > 0.75f && Physics.Linecast(bounds.center, bounds.center + offset,
                _staticWorldMask, QueryTriggerInteraction.Ignore)) continue;
            if (Clear(offset)) return true;
        }

        offset = Vector3.zero;
        var points = LevelGenerator.Instance ? LevelGenerator.Instance.LevelPathPoints : null;
        if (points == null) return false;
        float range = rooms.Count > 0 ? 8f : 5f;
        float bestSquared = range * range;
        LevelPoint nearest = null;
        foreach (var point in points)
        {
            if (!point || point.Truck) continue;
            if (point.Room && (point.Room.Truck || point.Room.Extraction ||
                (rooms.Count != 0 && !rooms.Contains(point.Room)))) continue;
            float squared = (point.transform.position - bounds.center).sqrMagnitude;
            if (squared >= bestSquared) continue;
            bestSquared = squared;
            nearest = point;
        }
        if (!nearest) return false;
        Vector3 position = nearest.transform.position;
        Vector3 destination = position + Vector3.up * (bounds.extents.y + 0.15f);
        if (Physics.Raycast(position + Vector3.up * 0.75f, Vector3.down, out var hit, 2.5f,
            _staticWorldMask, QueryTriggerInteraction.Ignore))
            destination = hit.point + Vector3.up * (bounds.extents.y + 0.04f);
        offset = destination - bounds.center;
        return Clear(offset);
    }

    private static void PhysGrabObjectGrabStartedPrefix(PhysGrabObject __instance)
    {
        ConfigEntry<bool> enabled = _enabled;
        if (enabled == null || !enabled.Value)
        {
            return;
        }
        enabled = _enableFirstGrabUnstuckGrace;
        if (enabled == null || !enabled.Value || __instance == null || !ActiveLevel() || (HasNeverBeenGrabbedRef != null && !HasNeverBeenGrabbedRef(__instance)) || __instance.GetComponent<ValuableObject>() == null)
        {
            return;
        }
        EnsureMasks();
        List<Collider> list = CollectEligibleColliders(__instance);
        if (list.Count == 0)
        {
            return;
        }
        float num = _minPenetrationThreshold?.Value ?? 0.025f;
        if (!ComputeStaticPenetration(__instance, list, num, out var totalPush, out var maxDepth, out var combinedBounds) || maxDepth < num)
        {
            return;
        }
        if (IsInProtectedRoom(combinedBounds.center, out var rooms)) return;
        float num2 = Mathf.Max(0f, _firstGrabGraceSeconds?.Value ?? 2f);
        if (num2 > 0f)
        {
            GrantBreakGrace(__instance, num2);
        }
        if (totalPush.sqrMagnitude > 0.0001f)
        {
            Vector3 vector = Vector3.ClampMagnitude(totalPush, 0.35f);
            Vector3 point = combinedBounds.center + vector;
            if (!IsInProtectedRoom(point, out List<RoomVolume> _) && IsInsideValidRoom(point, rooms))
            {
                Vector3 position = __instance.transform.position + vector;
                if (__instance.rb != null)
                {
                    __instance.rb.linearVelocity = Vector3.zero;
                    __instance.rb.angularVelocity = Vector3.zero;
                }
                __instance.Teleport(position, __instance.transform.rotation);
            }
        }
        Plugin.LogVerbose($"[SpawnUnclipFix] First-grab grace ({num2:F1}s) applied to embedded '{__instance.name}' (depth={maxDepth:F3}m).");
    }

    private static void GrantBreakGrace(PhysGrabObject pgo, float duration)
    {
        if (!(duration <= 0f))
        {
            pgo.OverrideIndestructible(duration);
            PhysGrabObjectImpactDetector physGrabObjectImpactDetector = ((ImpactDetectorRef != null) ? ImpactDetectorRef(pgo) : pgo.GetComponent<PhysGrabObjectImpactDetector>());
            if (physGrabObjectImpactDetector != null)
            {
                physGrabObjectImpactDetector.ImpactDisable(duration);
            }
        }
    }

    private static List<Collider> CollectEligibleColliders(PhysGrabObject pgo)
    {
        List<Collider> list = new List<Collider>(4);
        Collider[] componentsInChildren = pgo.GetComponentsInChildren<Collider>(includeInactive: false);
        foreach (Collider collider in componentsInChildren)
        {
            if (!(collider == null) && collider.enabled && !collider.isTrigger && collider.gameObject.activeInHierarchy)
            {
                bool flag = ((collider is BoxCollider || collider is SphereCollider || collider is CapsuleCollider) ? true : false);
                if (flag || collider is MeshCollider { convex: not false })
                {
                    list.Add(collider);
                }
            }
        }
        return list;
    }

    private static bool ComputeCombinedBounds(List<Collider> colliders, out Bounds combined)
    {
        bool flag = false;
        combined = default(Bounds);
        for (int i = 0; i < colliders.Count; i++)
        {
            Collider collider = colliders[i];
            if (!flag)
            {
                combined = collider.bounds;
                flag = true;
            }
            else
            {
                combined.Encapsulate(collider.bounds);
            }
        }
        if (flag)
        {
            return combined.size.sqrMagnitude > 1E-05f;
        }
        return false;
    }

    private static bool ComputeStaticPenetration(PhysGrabObject pgo, List<Collider> ownColliders, float minThreshold, out Vector3 totalPush, out float maxDepth, out Bounds combinedBounds, Vector3 offset = default)
    {
        totalPush = Vector3.zero;
        maxDepth = 0f;
        if (!ComputeCombinedBounds(ownColliders, out combinedBounds))
        {
            return false;
        }
        combinedBounds.center += offset;
        int num = Physics.OverlapBoxNonAlloc(combinedBounds.center, combinedBounds.extents + Vector3.one * 0.06f, OverlapBuffer, Quaternion.identity, _staticWorldMask, QueryTriggerInteraction.Ignore);
        if (num <= 0)
        {
            return false;
        }
        Vector3 positive = Vector3.zero;
        Vector3 negative = Vector3.zero;
        bool flag = false;
        for (int i = 0; i < num; i++)
        {
            Collider collider = OverlapBuffer[i];
            if (!IsStaticEnvironmentCollider(collider, pgo))
            {
                continue;
            }
            Transform transform = collider.transform;
            Vector3 position = transform.position;
            Quaternion rotation = transform.rotation;
            for (int j = 0; j < ownColliders.Count; j++)
            {
                Collider collider2 = ownColliders[j];
                Transform transform2 = collider2.transform;
                if (!Physics.ComputePenetration(collider2, transform2.position + offset, transform2.rotation, collider, position, rotation, out var direction, out var distance))
                {
                    continue;
                }
                if (distance > maxDepth)
                {
                    maxDepth = distance;
                }
                if (!(distance < minThreshold))
                {
                    flag = true;
                    Vector3 push = direction * (distance + SurfaceClearance);
                    positive = Vector3.Max(positive, push);
                    negative = Vector3.Min(negative, push);
                }
            }
        }
        if (flag)
        {
            totalPush = positive + negative;
        }
        return flag;
    }

    private static bool IsStaticEnvironmentCollider(Collider? hit, PhysGrabObject owner)
    {
        if (hit == null || !hit.enabled || hit.isTrigger)
        {
            return false;
        }
        Transform transform = hit.transform;
        if (transform == null || transform.IsChildOf(owner.transform))
        {
            return false;
        }
        Rigidbody attachedRigidbody = hit.attachedRigidbody;
        if (attachedRigidbody != null && !attachedRigidbody.isKinematic)
        {
            return false;
        }
        if (hit.GetComponentInParent<PhysGrabObject>() != null || hit.GetComponentInParent<PlayerAvatar>() != null || hit.GetComponentInParent<Enemy>() != null)
        {
            return false;
        }
        return true;
    }

    private static bool IsInProtectedRoom(Vector3 point, out List<RoomVolume> rooms)
    {
        rooms = new List<RoomVolume>(2);
        if (_roomVolumeMask == -1)
        {
            EnsureMasks();
        }
        int num = Physics.OverlapSphereNonAlloc(point, 0.05f, RoomBuffer, _roomVolumeMask, QueryTriggerInteraction.Collide);
        for (int i = 0; i < num; i++)
        {
            Collider collider = RoomBuffer[i];
            if (collider == null)
            {
                continue;
            }
            RoomVolume roomVolume = collider.GetComponent<RoomVolume>() ?? collider.GetComponentInParent<RoomVolume>();
            if (!(roomVolume == null))
            {
                if (roomVolume.Truck || roomVolume.Extraction)
                {
                    return true;
                }
                if (!rooms.Contains(roomVolume))
                {
                    rooms.Add(roomVolume);
                }
            }
        }
        return false;
    }

    private static bool IsInsideValidRoom(Vector3 point, List<RoomVolume> startRooms)
    {
        if (IsInProtectedRoom(point, out var destinations)) return false;
        if (startRooms.Count == 0) return true;
        foreach (var room in destinations)
            if (startRooms.Contains(room)) return true;
        return false;
    }
}
