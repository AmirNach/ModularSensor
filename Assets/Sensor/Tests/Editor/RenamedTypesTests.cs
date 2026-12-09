using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SensorSystem.Tests
{
    public class RenamedTypesTests
    {
        // Loaded from a real asset file: FormerlySerializedAs and MovedFrom apply when Unity imports YAML, which is how a
        // saved project loads. JsonUtility ignores FormerlySerializedAs, so it cannot test the renamed fields.
        private const string AssetPath = "Assets/__RenamedTypesTest.asset";

        private static SensorSettings LoadSettingsWithInjector(string className, string data)
        {
            string guid = AssetDatabase.FindAssets("t:MonoScript SensorSettings")
                .First(id => AssetDatabase.GUIDToAssetPath(id).EndsWith("/SensorSettings.cs"));
            string yaml = $@"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {{fileID: 0}}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {guid}, type: 3}}
  m_Name: __RenamedTypesTest
  m_EditorClassIdentifier:
  Root:
    rid: -2
  Injectors:
  - rid: 101
  references:
    version: 2
    RefIds:
    - rid: -2
      type: {{class: , ns: , asm: }}
    - rid: 101
      type: {{class: {className}, ns: SensorSystem, asm: Sensor.Runtime}}
      data:
{data}
";
            File.WriteAllText(AssetPath, yaml);
            AssetDatabase.ImportAsset(AssetPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<SensorSettings>(AssetPath);
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(AssetPath);
        }

        [Test]
        public void InjectorSavedUnderTheOldMisspelledName_StillLoads()
        {
            SensorSettings settings = LoadSettingsWithInjector("FakeRandomReflecedEntitiesDetections", "        LoopCount: 3");

            Assert.IsNotNull(settings);
            Assert.AreEqual(1, settings.Injectors.Count);
            var injector = settings.Injectors[0] as FakeRandomReflectedEntitiesDetections;
            Assert.IsNotNull(injector, "The old class name should map to the renamed class.");
            Assert.AreEqual(3, injector.SpawnTimers);
        }

        [Test]
        public void InjectorSavedWithTheOldFieldNames_StillLoads()
        {
            const string data = @"        EntityTypeToDistanceWeights:
        - EntityType: 2
          DistanceWeights:
          - Distance: 30
            Weight: 1
        MinTimeMinutes: 3
        MaxTimeMinutes: 4
        LoopCount: 2
        UseInfiniteDetections: 1
        MaxTotalDetections: 7
        ExpirationTimeMinutes: 5";
            SensorSettings settings = LoadSettingsWithInjector("FakeRandomReflectedEntitiesDetections", data);
            var injector = (FakeRandomReflectedEntitiesDetections)settings.Injectors[0];

            Assert.AreEqual(1, injector.FakeTypes.Count);
            Assert.AreEqual(EntityType.Vehicle, injector.FakeTypes[0].EntityType);
            Assert.AreEqual(30f, injector.FakeTypes[0].Distances[0].UpToMeters);
            Assert.AreEqual(1f, injector.FakeTypes[0].Distances[0].PercentOfThisType, "An old weight loads as a percent; the card then warns that it is not 100%.");
            Assert.AreEqual(3f, injector.MinSpawnIntervalMinutes);
            Assert.AreEqual(4f, injector.MaxSpawnIntervalMinutes);
            Assert.AreEqual(2, injector.SpawnTimers);
            Assert.IsTrue(injector.Unlimited);
            Assert.AreEqual(7, injector.MaxActiveFakes);
            Assert.AreEqual(5f, injector.LifetimeMinutes);
        }

        [Test]
        public void DetectableMembers_UseTheCorrectedSpelling()
        {
            var fake = new FakeDetectionInstance(Vector3.zero, EntityType.Drone);
            IDetectable detectable = fake;

            Assert.IsNotEmpty(detectable.GetIdentifier());
        }
    }
}
