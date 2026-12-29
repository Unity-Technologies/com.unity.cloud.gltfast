// SPDX-FileCopyrightText: 2024 Unity Technologies and the glTFast authors
// SPDX-License-Identifier: Apache-2.0

using System.Collections;
using System.Linq;
using GLTFast.Tests.Import;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

#if !GLTFAST_EDITOR_IMPORT_OFF
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
#endif

namespace GLTFast.Editor.Tests
{
    [TestFixture]
    class GltfImporterTest
    {
        const string k_TestPath = "Temp-glTF-tests";

#if !GLTFAST_EDITOR_IMPORT_OFF
        const string k_Issue53SourcePath = "Packages/com.unity.cloud.gltfast.tests/Tests/Resources/Issue53/NoMaterialTriangle.glb";

        [Test]
        public void DefaultMaterialSurvivesAnimationSettingReimports()
        {
            var destinationDirectory = $"Assets/{k_TestPath}/Issue53";
            if (!AssetDatabase.IsValidFolder(destinationDirectory))
            {
                AssetDatabase.CreateFolder($"Assets/{k_TestPath}", "Issue53");
            }

            var destination = $"{destinationDirectory}/NoMaterialTriangle.glb";
            AssetDatabase.DeleteAsset(destination);
            FileUtil.CopyFileOrDirectory(k_Issue53SourcePath, destination);
            AssetDatabase.ImportAsset(destination, ImportAssetOptions.ForceSynchronousImport);
            using (var importer = new SerializedObject(AssetImporter.GetAtPath(destination)))
            {
                var animationMethod = importer.FindProperty("importSettings.animationMethod");
                Assert.NotNull(animationMethod, "Could not find the Animation import setting.");
                Assert.AreEqual((int)GLTFast.AnimationMethod.Mecanim, animationMethod.enumValueIndex);
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(destination);
            Assert.NotNull(prefab, "The issue GLB should import as a GameObject.");
            var scenePath = $"{destinationDirectory}/Repro.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            AssertDefaultMaterial(destination, instance, "initial Mecanim import");

            SetAnimationMethod(destination, GLTFast.AnimationMethod.Legacy);
            AssertSavedSceneHasDefaultMaterial(destination, scenePath, "Mecanim to Legacy");

            SetAnimationMethod(destination, GLTFast.AnimationMethod.Mecanim);
            AssertSavedSceneHasDefaultMaterial(destination, scenePath, "Legacy to Mecanim");

            SetAnimationMethod(destination, GLTFast.AnimationMethod.Legacy);
            AssertSavedSceneHasDefaultMaterial(destination, scenePath, "repeated Legacy reimport");
        }

        static void SetAnimationMethod(string assetPath, GLTFast.AnimationMethod method)
        {
            var importer = AssetImporter.GetAtPath(assetPath);
            var serialized = new SerializedObject(importer);
            var animationMethod = serialized.FindProperty("importSettings.animationMethod");
            Assert.NotNull(animationMethod, "Could not find the Animation import setting.");
            animationMethod.enumValueIndex = (int)method;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            importer.SaveAndReimport();
        }

        static void AssertSavedSceneHasDefaultMaterial(string assetPath, string scenePath, string step)
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var instance = scene.GetRootGameObjects().First();
            AssertDefaultMaterial(assetPath, instance, step);
        }

        static void AssertDefaultMaterial(string assetPath, GameObject instance, string step)
        {
            var materials = AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Material>();
            Assert.IsTrue(materials.Any(material => material.name == "glTF-Default-Material"),
                $"The imported asset lost glTF-Default-Material after {step}.");
            var renderer = instance.GetComponentInChildren<Renderer>(true);
            Assert.NotNull(renderer, $"The imported scene has no renderer after {step}.");
            Assert.IsTrue(renderer.sharedMaterials.Length > 0 && renderer.sharedMaterials.All(material => material != null),
                $"The scene instance has a missing material after {step}.");
            Assert.IsTrue(renderer.sharedMaterials.Any(material => material.name == "glTF-Default-Material"),
                $"The scene instance does not use glTF-Default-Material after {step}.");
        }
#endif

        [OneTimeSetUp]
        public void OneTimeSetup()
        {
            if (!AssetDatabase.IsValidFolder($"Assets/{k_TestPath}"))
            {
                AssetDatabase.CreateFolder("Assets", k_TestPath);
                AssetDatabase.Refresh();
            }
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            AssetDatabase.DeleteAsset($"Assets/{k_TestPath}");
            AssetDatabase.Refresh();
        }

        [GltfTestCase("glTF-test-models", 65)]
        public IEnumerator GltfTestModels(GltfTestCaseSet testCaseSet, GltfTestCase testCase)
        {
#if GLTFAST_EDITOR_IMPORT_OFF
            Assert.Ignore("glTF Editor import is disabled via GLTFAST_EDITOR_IMPORT_OFF scripting define.");
#else
            GltfTestCaseRunner.AssertRequiredExtensions(testCase.requiredExtensions);
            var directories = testCase.relativeUri.Split('/');
            Assert.NotNull(directories);
            Assert.GreaterOrEqual(directories.Length, 2);

            var srcDir = "";
            var destDir = $"Assets/{k_TestPath}";

            for (var i = 0; i < directories.Length - 1; i++)
            {
                var dir = directories[i];
                srcDir = Path.Combine(srcDir, dir);
                destDir = Path.Combine(destDir, dir);
                if (i < directories.Length - 2 && !AssetDatabase.IsValidFolder(destDir))
                {
                    Directory.CreateDirectory(destDir);
                }
            }

            var destination = Path.Combine(destDir, directories[directories.Length - 1]);

            if (testCase.expectedLogCodes.Length > 0)
            {
                LogAssert.Expect(LogType.Error, $"Failed to import {destination.Replace('\\', '/')} (see inspector for details)");
            }

            if (!AssetDatabase.IsValidFolder(destDir))
            {
                var sourcePath = Path.Combine(testCaseSet.RootPath, srcDir);
                FileUtil.CopyFileOrDirectory(sourcePath, destDir);
                AssetDatabase.Refresh();
            }

            var importer = (GltfImporter)AssetImporter.GetAtPath(destination);
            Assert.NotNull(importer, $"No glTF importer at {destination}");

            GltfTestCaseRunner.AssertLogItems(importer.reportItems, testCase);
#endif
            yield return null;
        }
    }
}
