using System;
using System.Reflection;
using MGSC;
using UnityEngine;

namespace GRK12_Reserve
{
    /// <summary>
    /// Deliberately minimal faction registration for isolation testing.
    /// The GRK-12 record inherits all gameplay values and its alliance from RealWare.
    /// Only the identity, enabled flag and descriptor reference are changed.
    /// </summary>
    internal static class FactionRegistrar
    {
        internal const string FactionId = "grk12_reserve";
        // Kept for compatibility with the dormant DiagnosticReporter source file.
        internal const string AllianceId = "grk12_reserve_alliance";
        internal const string StationId = "grk12_mars_pole";

        private const BindingFlags CloneFlags =
            BindingFlags.Instance | BindingFlags.NonPublic;

        internal static void RegisterFactionCore()
        {
            RegisterFactionRecord();

            // Portrait data is optional. A portrait problem must never prevent
            // the faction record itself from being registered.
            try
            {
                RegisterFactionPortrait();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GRK-12] Optional RealWare portrait clone failed: " + exception);
            }
        }

        private static void RegisterFactionRecord()
        {
            FactionRecord record = Data.Factions.GetRecord(FactionId);
            object indexedObject = Data.Descriptors["factions"].GetDescriptor(FactionId);
            FactionDescriptor descriptor = indexedObject as FactionDescriptor;

            if (indexedObject != null && descriptor == null)
            {
                throw new InvalidOperationException(
                    "The GRK-12 faction descriptor entry has an unexpected type: "
                    + indexedObject.GetType().FullName);
            }

            if (descriptor == null && record != null)
                descriptor = record.ContentDescriptor as FactionDescriptor;

            if (descriptor == null)
            {
                FactionDescriptor donor =
                    Data.Descriptors["factions"].GetDescriptor("RealWare") as FactionDescriptor;

                if (donor == null)
                    throw new InvalidOperationException("The vanilla RealWare faction descriptor is missing.");

                descriptor = UnityEngine.Object.Instantiate(donor);
                if (descriptor == null)
                    throw new InvalidOperationException("Could not clone the RealWare faction descriptor.");
            }

            if (Data.Descriptors["factions"].GetDescriptor(FactionId) == null)
                Data.Descriptors["factions"].AddDescriptor(FactionId, descriptor);

            // If a descriptor was already indexed, that indexed object is the
            // authoritative one. Keep the record and descriptor table synchronized.
            FactionDescriptor finalDescriptor =
                Data.Descriptors["factions"].GetDescriptor(FactionId) as FactionDescriptor;
            if (finalDescriptor == null)
                throw new InvalidOperationException("The GRK-12 faction descriptor could not be indexed.");

            if (record == null)
            {
                FactionRecord donorRecord = Data.Factions.GetRecord("RealWare");
                record = ShallowClone(donorRecord) as FactionRecord;

                if (record == null)
                    throw new InvalidOperationException("Could not clone the vanilla RealWare faction record.");

                record.Id = FactionId;
                record.Enabled = true;
                record.ContentDescriptor = finalDescriptor;
                Data.Factions.AddRecord(FactionId, record);
                record = Data.Factions.GetRecord(FactionId);
            }
            else
            {
                // Do not normalize gameplay fields. Preserve the donor's values,
                // changing only what is required to identify and enable this clone.
                record.Enabled = true;
                record.ContentDescriptor = finalDescriptor;
            }

            if (record == null)
                throw new InvalidOperationException("The GRK-12 faction record was not retrievable after insertion.");

            string allianceId = record.AllianceType;
            bool allianceExists = !string.IsNullOrEmpty(allianceId)
                && Data.Alliances.GetRecord(allianceId) != null;

            Debug.Log("[GRK-12] Minimal faction core: id=" + record.Id
                + "; enabled=" + record.Enabled
                + "; alliance=" + (allianceId ?? "<null>")
                + "; allianceExists=" + allianceExists
                + "; descriptor=" + finalDescriptor.GetType().Name + ".");
        }

        private static void RegisterFactionPortrait()
        {
            const string donorId = "faction_RealWare";
            string portraitId = "faction_" + FactionId;

            var record = Data.Portraits.GetRecord(portraitId);
            object indexedObject = Data.Descriptors["portraits"].GetDescriptor(portraitId);
            PortraitDescriptor descriptor = indexedObject as PortraitDescriptor;

            if (indexedObject != null && descriptor == null)
            {
                throw new InvalidOperationException(
                    "The GRK-12 portrait descriptor entry has an unexpected type: "
                    + indexedObject.GetType().FullName);
            }

            if (descriptor == null && record != null)
                descriptor = record.ContentDescriptor as PortraitDescriptor;

            if (descriptor == null)
            {
                PortraitDescriptor donor =
                    Data.Descriptors["portraits"].GetDescriptor(donorId) as PortraitDescriptor;

                if (donor == null)
                    throw new InvalidOperationException("The vanilla RealWare portrait descriptor is missing.");

                descriptor = UnityEngine.Object.Instantiate(donor);
                if (descriptor == null)
                    throw new InvalidOperationException("Could not clone the RealWare portrait descriptor.");
            }

            if (Data.Descriptors["portraits"].GetDescriptor(portraitId) == null)
                Data.Descriptors["portraits"].AddDescriptor(portraitId, descriptor);

            PortraitDescriptor finalDescriptor =
                Data.Descriptors["portraits"].GetDescriptor(portraitId) as PortraitDescriptor;
            if (finalDescriptor == null)
                throw new InvalidOperationException("The GRK-12 portrait descriptor could not be indexed.");

            if (record == null)
            {
                Data.Portraits.AddRecord(portraitId, new()
                {
                    Id = portraitId,
                    ContentDescriptor = finalDescriptor
                });
                record = Data.Portraits.GetRecord(portraitId);
            }
            else
            {
                record.ContentDescriptor = finalDescriptor;
            }

            if (record == null || record.ContentDescriptor == null)
                throw new InvalidOperationException("The GRK-12 portrait record was not registered.");

            Debug.Log("[GRK-12] Optional RealWare portrait registered for " + portraitId + ".");
        }

        private static object ShallowClone(object source)
        {
            if (source == null)
                return null;

            MethodInfo method = typeof(object).GetMethod("MemberwiseClone", CloneFlags);
            if (method == null)
                throw new MissingMethodException(typeof(object).FullName, "MemberwiseClone");

            return method.Invoke(source, null);
        }
    }
}
