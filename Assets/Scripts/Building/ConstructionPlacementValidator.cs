using System;
using Client.Player;
using Client.Terrain;
using UnityEngine;

namespace Building
{
    [DisallowMultipleComponent]
    public class ConstructionPlacementValidator : MonoBehaviour
    {
        [SerializeField] private RuntimePlotManager plotManager;
        [SerializeField] private BuildZoneService buildZoneService;
        [SerializeField] private bool requireBuilderClass = true;
        [SerializeField] private bool enforceBuildZones = true;

        public bool TryFinalizePlacement(ConstructionInstance instance, out string failureReason)
        {
            failureReason = null;
            if (instance == null)
            {
                return false;
            }

            if (requireBuilderClass && !PlayerClassStateManager.IsArkitectAvailable)
            {
                failureReason = "Only builders can finalize construction placements.";
                return false;
            }

            if (!TryGetBounds(instance, out var bounds))
            {
                failureReason = "Unable to resolve construction bounds for placement.";
                return false;
            }

            EnsureDependencies();

            if (plotManager == null)
            {
                failureReason = "No plot manager is available to validate construction placement.";
                return false;
            }

            if (!plotManager.TryGetPlotContainingBounds(bounds, out var plot))
            {
                failureReason = "Construction placement must be inside an owned plot.";
                return false;
            }

            if (!plot.BuildZoneValid)
            {
                failureReason = string.IsNullOrWhiteSpace(plot.BuildZoneFailureReason)
                    ? "Construction placement is not inside a valid build zone."
                    : plot.BuildZoneFailureReason;
                return false;
            }

            if (enforceBuildZones && buildZoneService != null && buildZoneService.HasActiveZones)
            {
                if (!buildZoneService.ValidatePlacement(bounds, out var zoneFailure))
                {
                    failureReason = zoneFailure;
                    return false;
                }
            }

            instance.AssignPlotId(plot.PlotId);
            return true;
        }

        private void EnsureDependencies()
        {
            if (plotManager == null)
            {
                plotManager = FindFirstObjectByType<RuntimePlotManager>();
            }

            if (buildZoneService == null)
            {
                buildZoneService = BuildZoneService.Instance;
            }
        }

        private static bool TryGetBounds(ConstructionInstance instance, out Bounds bounds)
        {
            bounds = default;
            if (instance == null)
            {
                return false;
            }

            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers != null && renderers.Length > 0)
            {
                bounds = renderers[0].bounds;
                for (var i = 1; i < renderers.Length; i++)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }

                return true;
            }

            var colliders = instance.GetComponentsInChildren<Collider>(true);
            if (colliders != null && colliders.Length > 0)
            {
                bounds = colliders[0].bounds;
                for (var i = 1; i < colliders.Length; i++)
                {
                    bounds.Encapsulate(colliders[i].bounds);
                }

                return true;
            }

            bounds = new Bounds(instance.transform.position, Vector3.zero);
            return false;
        }
    }
}
