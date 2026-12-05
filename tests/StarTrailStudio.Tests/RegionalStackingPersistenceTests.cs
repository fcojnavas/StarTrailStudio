using System.IO;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Infrastructure;

namespace StarTrailStudio.Tests;

internal static class RegionalStackingPersistenceTests
{
    public static async Task Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-region-compat-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, "region.stproj");
            var store = new ProjectDocumentStore();
            foreach (int version in new[] { 1, 2, 3 })
            {
                await File.WriteAllTextAsync(path, "{\"formatVersion\":" + version + ",\"stacking\":{\"groundMethod\":\"darken\"}}");
                var legacy = await store.LoadAsync(path);
                if (legacy.Stacking.SkyMethod != GroundStackingMethod.Lighten || legacy.Stacking.GroundMethod != GroundStackingMethod.Darken || legacy.Stacking.UsesReference)
                {
                    throw new InvalidOperationException("Legacy project regional defaults changed.");
                }
            }
            var document = new ProjectDocument { Stacking = new() { SkyMethod = GroundStackingMethod.SingleFrame, GroundMethod = GroundStackingMethod.RejectionMean, ReferenceFramePath = Path.Combine(directory, "regional-fixture.tiff") } };
            await store.SaveAsync(document, path);
            var loaded = await store.LoadAsync(path);
            if (loaded.FormatVersion != 4 || loaded.Stacking.SkyMethod != GroundStackingMethod.SingleFrame || loaded.Stacking.GroundMethod != GroundStackingMethod.RejectionMean || loaded.Stacking.ReferenceFramePath != document.Stacking.ReferenceFramePath)
            {
                throw new InvalidOperationException("Project lost the chosen methods or reference path.");
            }
        }
        finally { Directory.Delete(directory, true); }
    }
}
