using HarmonyLib;
using Interactables.Interobjects;
using MapGeneration;
using MapGeneration.StaticHelpers;
using ProjectMER.Features.Objects;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectMER.Patches;

[HarmonyPatch(typeof(RoomUtils), nameof(RoomUtils.TryRaycastRoom))]
public class TryRaycastRoomFix
{
    /// <summary>Ближайшие компоненты у коллайдера и его родителей; корень иерархии — чтобы заметить перенос объекта под другого родителя.</summary>
    private struct Owners
    {
        public Transform Root;
        public IRoomObject? RoomObject;
        public RoomIdentifier? Room;
        public MapEditorObject? MapEditorObject;
        public ElevatorChamber? Chamber;

        /// <summary>Все найденные компоненты живы и корень иерархии тот же.</summary>
        public readonly bool IsValidFor(Transform transform) =>
            Root == transform.root &&
            (RoomObject == null || (RoomObject as Object) != null) &&
            (Room is null || Room != null) &&
            (MapEditorObject is null || MapEditorObject != null) &&
            (Chamber is null || Chamber != null);
    }

    // shortcut: записи удалённых коллайдеров не вычищаются по одной — кэш сбрасывается целиком при переполнении.
    private const int MaxCachedColliders = 20000;
    private static readonly Dictionary<int, Owners> OwnersByCollider = new();

    public static bool Prefix(Vector3 pos, Vector3 dir, ref bool __result, out RoomIdentifier room)
    {
        if (Physics.Raycast(new Ray(pos, dir), out RaycastHit hitInfo,
                15f, (int)RoomUtils.RoomDetectionMask) && (Object)hitInfo.collider != (Object)null)
        {
            Transform transform = hitInfo.collider.transform;
            bool cached = ProjectMER.Singleton?.Config?.CacheRoomRaycast == true;
            Owners owners = cached ? GetCachedOwners(hitInfo.collider, transform) : default;

            IRoomObject? comp1 = cached ? owners.RoomObject : transform.TryGetComponentInParent(out IRoomObject found1) ? found1 : null;
            if (comp1 != null && comp1.OriginalRoom != null)
            {
                room = comp1.OriginalRoom;
                __result = true;
                return false;
            }

            room = cached ? owners.Room! : transform.TryGetComponentInParent(out RoomIdentifier found2) ? found2 : null!;
            if (room != null)
            {
                __result = true;
                return false;
            }

            MapEditorObject? mapEditorObject = cached ? owners.MapEditorObject : transform.TryGetComponentInParent(out MapEditorObject found3) ? found3 : null;
            if (mapEditorObject != null && mapEditorObject.CurrentRoom)
            {
                room = mapEditorObject.CurrentRoom.Identifier;
                __result = true;
                return false;
            }

            ElevatorChamber? comp2 = cached ? owners.Chamber : transform.TryGetComponentInParent(out ElevatorChamber found4) ? found4 : null;
            if (comp2 != null)
            {
                room = comp2.CurrentRoom;
                __result = (Object)room != (Object)null;
                return false;
            }
        }

        room = null;
        __result = false;
        return false;
    }

    private static Owners GetCachedOwners(Collider collider, Transform transform)
    {
        int id = collider.GetInstanceID();
        if (OwnersByCollider.TryGetValue(id, out Owners owners) && owners.IsValidFor(transform))
            return owners;

        if (OwnersByCollider.Count >= MaxCachedColliders)
            OwnersByCollider.Clear();

        owners = new Owners
        {
            Root = transform.root,
            RoomObject = transform.TryGetComponentInParent(out IRoomObject roomObject) ? roomObject : null,
            Room = transform.TryGetComponentInParent(out RoomIdentifier room) ? room : null,
            MapEditorObject = transform.TryGetComponentInParent(out MapEditorObject mapEditorObject) ? mapEditorObject : null,
            Chamber = transform.TryGetComponentInParent(out ElevatorChamber chamber) ? chamber : null,
        };
        OwnersByCollider[id] = owners;
        return owners;
    }
}
