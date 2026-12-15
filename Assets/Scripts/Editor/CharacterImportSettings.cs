using UnityEditor;
using UnityEngine;

namespace ElectricRide.EditorTools
{
    /// <summary>
    /// Import settings for the character made with Blender (tools/make_character.py):
    /// Humanoid avatar created from the model's T-pose, no imported materials (URP
    /// materials are assigned at runtime), and looping in-place clips for the motion
    /// capture (Idle, Walk, Run).
    /// </summary>
    public sealed class CharacterImportSettings : AssetPostprocessor
    {
        static bool IsRider(string path)
        {
            string p = path.Replace('\\', '/');
            return p.EndsWith("/Resources/ElectricRide/Characters/Rider.fbx") || p.EndsWith("/Resources/ElectricRide/Characters/RiderF.fbx");
        }

        void OnPreprocessModel()
        {
            if (!IsRider(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.optimizeGameObjects = false;
            importer.importAnimation = true;
            importer.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
        }

        void OnPreprocessAnimation()
        {
            if (!IsRider(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                var c = clips[i];
                string n = c.name;
                int bar = n.LastIndexOf('|');
                if (bar >= 0) n = n.Substring(bar + 1);
                c.name = n;
                bool once = n == "Fall" || n == "GetUp" || n == "Jump";
                c.loopTime = !once;
                c.loopPose = !once;
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                // root height from the feet: the lowest foot stays on the ground (the CMU
                // actor's hips are higher than the character's, which made it float)
                c.keepOriginalPositionY = false;
                c.heightFromFeet = true;
                c.keepOriginalPositionXZ = true;
                clips[i] = c;
            }
            importer.clipAnimations = clips;
        }
    }
}
