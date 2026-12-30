using System.Collections.Generic;
using UnityEngine;

namespace ProjectTest.Mobile
{
    /// <summary>
    /// Builds the standing player body from the Mixamo export placed in Resources/GameMenu/Idle.
    /// The FBX has to be downloaded With Skin: an animation-only export carves the mesh out,
    /// leaving nothing to deform, and then the previous static model keeps showing instead.
    /// </summary>
    public static class PlayerIdleAnimation
    {
        private const string ResourcePath = "GameMenu/Idle";
        private const string WalkPath = "GameMenu/Walk";
        private const string RunPath = "GameMenu/Run";
        public const string StateIdle = "Idle";
        public const string StateWalk = "Walk";
        public const string StateRun = "Run";
        public const float StandardHeight = 1.8f;
        private static readonly string[] OutfitItemNames = { "Backpack", "Glasses", "Shirt", "Pants" };

        /// <summary>Instantiates the animated body under the visual root and starts the idle loop.</summary>
        public static GameObject TryBuild(Transform parent, float height = StandardHeight, bool usePlayerGraph = false)
        {
            GameObject asset = Resources.Load<GameObject>(ResourcePath);
            if (asset == null)
            {
                Debug.LogWarning("Mixamo body is missing at Resources/GameMenu/Idle. " +
                    "Download Idle.fbx from Mixamo with Skin and replace the file there.");
                return null;
            }
            return Assemble(asset, parent, height, usePlayerGraph);
        }

        /// <summary>
        /// Game scenes that already own a static body get the animated character dropped
        /// on top of it, so the standing pose is visible while the old model stays in the scene file.
        /// </summary>
        public static GameObject ReplaceStaticVisual(Transform visualRoot, float height = StandardHeight)
        {
            if (visualRoot == null) return null;
            Renderer[] present = visualRoot.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in present)
                if (renderer is SkinnedMeshRenderer) return null; // an animated body already lives here
            GameObject asset = Resources.Load<GameObject>(ResourcePath);
            if (asset == null) return null;
            GameObject character = Assemble(asset, visualRoot, height);
            if (character == null) return null;
            foreach (Renderer renderer in present)
                if (!BelongsToOutfit(renderer.transform)) renderer.enabled = false;
            return character;
        }

        private static GameObject Assemble(GameObject asset, Transform parent, float height, bool usePlayerGraph = false)
        {
            GameObject character = Object.Instantiate(asset, parent, false);
            character.name = "Idle body";
            Renderer[] renderers = character.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                Object.Destroy(character);
                Debug.LogError("Idle.fbx carries no skinned meshes. Download it from Mixamo again " +
                    "with 'With Skin', overwrite Assets/Resources/GameMenu/Idle.fbx and let Unity reimport.");
                return null;
            }
            foreach (Renderer renderer in renderers)
                if (renderer is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            // The drawn skin never follows the node transforms: a vertex lands on
            // boneWorld * bindPose * vertex. The skeleton already stands at a human scale,
            // so the bind data of every skinned mesh is calibrated onto it instead.
            float skinScale = CalibrateSkin(character, renderers, height);
            Bounds bounds = SkinnedApproxBounds(renderers);
            character.transform.position += Vector3.up * -bounds.min.y;
            character.AddComponent<MaleTextureClothing>().Bind(character.transform);
            Transform hips = null;
            foreach (Transform child in character.GetComponentsInChildren<Transform>(true))
                if (child.name.Contains("Hips")) { hips = child; break; }
            Debug.Log($"PlayerIdle: renderers={renderers.Length}, skinScale={skinScale:0.####}, " +
                $"bodyHeight={bounds.size.y:0.###}, rootScale={character.transform.localScale.y:0.####}, " +
                $"hips={(hips != null ? hips.position.y.ToString("0.###") : "none")}, world={character.transform.position:0.##}", character);
            // The local player may be created while inactive, immediately before
            // GameSession adds its movement component. NPCs use PlayStates below.
            if(usePlayerGraph || parent.GetComponentInParent<MobilePlayerController>(true) ||
                (parent.parent && !parent.parent.gameObject.activeSelf && parent.parent.name=="Player")){
                var graph=Resources.Load<RuntimeAnimatorController>("Stride/Player");
                if(graph){
                    var player=character.GetComponent<Animator>();
                    if(!player)player=character.AddComponent<Animator>();
                    player.applyRootMotion=false;
                    player.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                    player.runtimeAnimatorController=graph;
                    return character;
                }
                Debug.LogError("Player locomotion has not been baked");
            }
            PlayStates(character);
            return character;
        }

        /// <summary>Rescales the bind poses of every skinned mesh so the body spans the standard height.</summary>
        private static float CalibrateSkin(GameObject character, Renderer[] renderers, float height)
        {
            Bounds bounds = SkinnedApproxBounds(renderers);
            float measured = bounds.size.y;
            if (measured < 0.0001f) return 1f;
            float scale = height / measured;
            if (Mathf.Abs(scale - 1f) < 0.02f) return 1f;
            // Scaling around the body's own center keeps the shape in place; scaling around
            // the world origin would slide it across the scene.
            Matrix4x4 correction = Matrix4x4.Translate(bounds.center) * Matrix4x4.Scale(Vector3.one * scale)
                * Matrix4x4.Translate(-bounds.center);
            SkinMeshCleanup cleanup = character.GetComponent<SkinMeshCleanup>();
            if (cleanup == null) cleanup = character.AddComponent<SkinMeshCleanup>();
            foreach (Renderer renderer in renderers)
            {
                SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
                if (skinned == null || skinned.sharedMesh == null) continue;
                Mesh copy = Object.Instantiate(skinned.sharedMesh);
                copy.name = skinned.sharedMesh.name + " (rescaled skin)";
                Matrix4x4[] bindPoses = copy.bindposes;
                for (int i = 0; i < bindPoses.Length; i++) bindPoses[i] = correction * bindPoses[i];
                copy.bindposes = bindPoses;
                skinned.sharedMesh = copy;
                cleanup.meshes.Add(copy);
            }
            return scale;
        }

        /// <summary>
        /// Approximate skinned AABB: every bind corner pushed through the root bone world
        /// matrix, the same chain the skinning itself uses. Node transform bounds lie here.
        /// </summary>
        private static Bounds SkinnedApproxBounds(Renderer[] renderers)
        {
            Bounds total = new Bounds(Vector3.zero, Vector3.zero);
            bool started = false;
            foreach (Renderer renderer in renderers)
            {
                SkinnedMeshRenderer skinned = renderer as SkinnedMeshRenderer;
                if (skinned == null || skinned.sharedMesh == null)
                {
                    if (!started) { total = renderer.bounds; started = true; }
                    else total.Encapsulate(renderer.bounds);
                    continue;
                }
                Mesh mesh = skinned.sharedMesh;
                Matrix4x4 bind = Matrix4x4.identity;
                int index = RootBoneIndex(skinned);
                if (skinned.rootBone != null) bind = skinned.rootBone.localToWorldMatrix * mesh.bindposes[index];
                else bind = skinned.transform.localToWorldMatrix * mesh.bindposes[index];
                Vector3 center = mesh.bounds.center, extents = mesh.bounds.extents;
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = center + new Vector3(extents.x * x, extents.y * y, extents.z * z);
                    Vector3 world = bind * corner;
                    if (!started) { total = new Bounds(world, Vector3.zero); started = true; }
                    else total.Encapsulate(world);
                }
            }
            return total;
        }

        private static int RootBoneIndex(SkinnedMeshRenderer skinned)
        {
            Transform root = skinned.rootBone;
            Transform[] bones = skinned.bones;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] == root) return i;
            return 0;
        }

        /// <summary>Runtime bind-pose copies must die together with the body they belong to.</summary>
        private sealed class SkinMeshCleanup : MonoBehaviour
        {
            public readonly List<Mesh> meshes = new List<Mesh>();
            private void OnDestroy() { foreach (Mesh mesh in meshes) if (mesh != null) Destroy(mesh); }
        }

        private static void PlayStates(GameObject character)
        {
            Animation player = character.AddComponent<Animation>();
            player.playAutomatically = false;
            AddState(player, StateIdle, Resources.LoadAll<AnimationClip>(ResourcePath), "Idle.fbx");
            AddState(player, StateWalk, Resources.LoadAll<AnimationClip>(WalkPath), "Walk.fbx");
            AddState(player, StateRun, Resources.LoadAll<AnimationClip>(RunPath), "Run.fbx");
            if (player.GetClip(StateIdle) == null)
            {
                Debug.LogWarning("No idle clip available. The body stays static until it moves.");
                return;
            }
            player.clip = player[StateIdle].clip;
            player.Play(StateIdle);
        }

        private static void AddState(Animation player, string state, AnimationClip[] candidates, string source)
        {
            AnimationClip clip = LongestClip(candidates);
            if (clip == null)
            {
                Debug.Log($"PlayerIdleAnimation: {source} carries no clips — the '{state}' state stays disabled.");
                return;
            }
            clip.legacy = true; // the clip keeps playing without an editor-built AnimatorController
            clip.wrapMode = WrapMode.Loop;
            player.AddClip(clip, state);
        }

        private static AnimationClip LongestClip(AnimationClip[] candidates)
        {
            if (candidates == null) return null;
            AnimationClip best = null;
            foreach (AnimationClip clip in candidates)
                if (clip != null && (best == null || clip.length > best.length)) best = clip;
            return best;
        }

        /// <summary>
        /// Switches idle/walk/run by planar speed; safe to call every frame. Walk/Run clips
        /// come from the Mixamo exports of the same character, so the bone paths line up.
        /// </summary>
        public static void ApplyLocomotion(Transform visualRoot, float speed, float runSpeed)
        {
            if (visualRoot == null) return;
            ApplyStride(visualRoot.GetComponentInChildren<Animation>(), speed, runSpeed, false);
        }

        public static void ApplyStride(Animation animation, float speed, float runSpeed, bool backward)
        {
            if (animation == null) return;
            LocomotionState state = animation.GetComponent<LocomotionState>();
            if (state == null) state = animation.gameObject.AddComponent<LocomotionState>();
            // Hysteresis prevents repeated crossfades along a joystick speed threshold.
            float run = runSpeed * (state.Current == StateRun ? .91f : 1.04f);
            string target = speed >= run ? StateRun : speed > (state.Current == StateIdle ? .29f : .16f) ? StateWalk : StateIdle;
            var clip = animation[target];
            if (clip == null && target == StateRun) { target = StateWalk; clip = animation[target]; }
            if (clip == null) { target = StateIdle; clip = animation[target]; }
            if (clip == null) return;
            if (target != StateIdle)
            {
                float cadence = Mathf.Clamp(speed / (target == StateRun ? 4.25f : 1.85f), .55f, 1.38f);
                clip.speed = backward ? -cadence : cadence;
            }
            // A teleport, a disabled visual or another action may have stopped
            // the clip without changing the cached locomotion state.
            if (state.Current == target && animation.IsPlaying(target)) return;
            var previous = state.Current == null ? null : animation[state.Current];
            bool movingTransition = previous != null && previous.enabled &&
                target != StateIdle && state.Current != StateIdle;
            float phase = movingTransition ? Mathf.Repeat(previous.normalizedTime, 1) : 0;
            state.Current = target;
            animation.CrossFade(target, target == StateIdle ? .21f : .15f);
            if (movingTransition) clip.normalizedTime = phase;
        }

        /// <summary>Remembers the locomotion state so CrossFade fires once per switch.</summary>
        private sealed class LocomotionState : MonoBehaviour
        {
            public string Current;
        }

        private static bool BelongsToOutfit(Transform transform)
        {
            while (transform != null)
            {
                foreach (string name in OutfitItemNames)
                    if (transform.name == name) return true;
                transform = transform.parent;
            }
            return false;
        }
    }
}
