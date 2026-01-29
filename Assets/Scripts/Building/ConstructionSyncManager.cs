using System;
using System.Collections.Generic;
using Client.Building;
using Client.Terrain;
using UnityEngine;

namespace Building
{
    [DisallowMultipleComponent]
    public class ConstructionSyncManager : MonoBehaviour
    {
        private const string StructureType = "construction";
        private const string ChangeType = "construction:place";

        [SerializeField] private TerrainSyncManager terrainSyncManager;
        [SerializeField] private TerrainRegionManager regionManager;
        [SerializeField] private FloatModeController floatModeController;

        private readonly List<PendingPlacement> _pendingPlacements = new();

        private void Awake()
        {
            if (terrainSyncManager == null)
            {
                terrainSyncManager = FindFirstObjectByType<TerrainSyncManager>(FindObjectsInactive.Include);
            }

            if (regionManager == null)
            {
                regionManager = FindFirstObjectByType<TerrainRegionManager>(FindObjectsInactive.Include);
            }

            if (floatModeController == null)
            {
                floatModeController = FindFirstObjectByType<FloatModeController>(FindObjectsInactive.Include);
            }
        }

        private void OnEnable()
        {
            if (floatModeController != null)
            {
                floatModeController.PlacementFinalized += OnPlacementFinalized;
            }

            if (terrainSyncManager != null)
            {
                terrainSyncManager.ChunkUpdated += OnChunkUpdated;
            }
        }

        private void OnDisable()
        {
            if (floatModeController != null)
            {
                floatModeController.PlacementFinalized -= OnPlacementFinalized;
            }

            if (terrainSyncManager != null)
            {
                terrainSyncManager.ChunkUpdated -= OnChunkUpdated;
            }
        }

        private void OnPlacementFinalized(ConstructionInstance instance)
        {
            if (instance == null)
            {
                return;
            }

            if (regionManager == null || terrainSyncManager == null)
            {
                Debug.LogWarning("ConstructionSyncManager is missing terrain dependencies.");
                return;
            }

            if (!regionManager.TryGetChunkCoordinates(instance.transform.position, out _, out var chunkCoords, out _))
            {
                Debug.LogWarning("ConstructionSyncManager could not resolve chunk coordinates for placement.");
                return;
            }

            if (terrainSyncManager.TryResolveChunkId(chunkCoords, out var chunkId))
            {
                SubmitPlacement(instance, chunkId);
                return;
            }

            EnqueuePlacement(instance, chunkCoords);
        }

        private void EnqueuePlacement(ConstructionInstance instance, Vector2Int chunkCoords)
        {
            if (instance == null)
            {
                return;
            }

            var id = instance.ConstructionId;
            if (string.IsNullOrWhiteSpace(id))
            {
                return;
            }

            for (var i = 0; i < _pendingPlacements.Count; i++)
            {
                if (string.Equals(_pendingPlacements[i].ConstructionId, id, StringComparison.OrdinalIgnoreCase))
                {
                    _pendingPlacements[i] = new PendingPlacement(id, instance, chunkCoords);
                    return;
                }
            }

            _pendingPlacements.Add(new PendingPlacement(id, instance, chunkCoords));
        }

        private void OnChunkUpdated(RealmChunkState _)
        {
            FlushQueue();
        }

        private void FlushQueue()
        {
            if (terrainSyncManager == null || _pendingPlacements.Count == 0)
            {
                return;
            }

            for (var i = _pendingPlacements.Count - 1; i >= 0; i--)
            {
                var entry = _pendingPlacements[i];
                if (entry.Instance == null)
                {
                    _pendingPlacements.RemoveAt(i);
                    continue;
                }

                if (!terrainSyncManager.TryResolveChunkId(entry.ChunkCoords, out var chunkId))
                {
                    continue;
                }

                SubmitPlacement(entry.Instance, chunkId);
                _pendingPlacements.RemoveAt(i);
            }
        }

        private void SubmitPlacement(ConstructionInstance instance, string chunkId)
        {
            if (terrainSyncManager == null || instance == null || string.IsNullOrWhiteSpace(chunkId))
            {
                return;
            }

            var payload = new ConstructionChunkData
            {
                state = instance.CaptureState()
            };

            var mutation = new RealmChunkChangeRequest
            {
                changeType = ChangeType,
                structures = new[]
                {
                    new RealmChunkStructureMutation
                    {
                        structureId = instance.ConstructionId,
                        structureType = StructureType,
                        data = JsonUtility.ToJson(payload),
                        isDeleted = false
                    }
                }
            };

            terrainSyncManager.SubmitChunkMutation(
                chunkId,
                mutation,
                null,
                _ =>
                {
                    instance.SetPlacementState(ConstructionPlacementState.Placed);
                    instance.Persist();
                },
                error =>
                {
                    if (error != null)
                    {
                        Debug.LogWarning($"Construction placement failed: {error.Message}");
                    }

                    instance.SetPlacementState(ConstructionPlacementState.Failed);
                    instance.Persist();
                });
        }

        private readonly struct PendingPlacement
        {
            public readonly string ConstructionId;
            public readonly ConstructionInstance Instance;
            public readonly Vector2Int ChunkCoords;

            public PendingPlacement(string constructionId, ConstructionInstance instance, Vector2Int chunkCoords)
            {
                ConstructionId = constructionId;
                Instance = instance;
                ChunkCoords = chunkCoords;
            }
        }
    }
}
