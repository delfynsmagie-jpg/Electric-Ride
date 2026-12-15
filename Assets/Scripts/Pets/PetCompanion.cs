using ElectricRide.Core;
using ElectricRide.Player;
using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.Pets
{
    /// <summary>
    /// The adopted animal that goes everywhere with the player: it trots a little behind
    /// them on foot, sits when they stop, and hops into a basket fixed to the front of the
    /// scooter when they ride (it wags its tail and looks at the road). If it ever gets
    /// stuck or far behind, it catches up next to the player.
    /// </summary>
    public sealed class PetCompanion : MonoBehaviour
    {
        public static PetCompanion Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        public PlayerController player;
        public PetCatalog.Species species;
        public string petName;

        PetRig rig;
        PetAnimator anim;
        Transform basket;
        ScooterController basketScooter;
        float yaw, stillTimer, stuckTimer;
        Vector3 lastPos;

        /// <summary>Puts the profile's companion in the world (or removes it if there is none).</summary>
        public static PetCompanion Refresh(PlayerController player)
        {
            if (Current != null)
            {
                Current.RemoveBasket();
                Kill(Current.gameObject);
                Current = null;
            }
            var profile = PlayerProfile.Ensure();
            if (player == null || profile.companion < 0 || profile.companion >= profile.pets.Count) return null;
            var pet = profile.pets[profile.companion];
            var sp = PetCatalog.Get(pet.species);
            if (sp == null) return null;
            var rig = PetModel.Build(null, sp, PetCatalog.GetCoat(sp, pet.coat), pet.collar, pet.name);
            var c = rig.gameObject.AddComponent<PetCompanion>();
            c.player = player;
            c.species = sp;
            c.petName = pet.name;
            c.rig = rig;
            c.anim = rig.gameObject.AddComponent<PetAnimator>();
            c.anim.lookTarget = player.transform;
            Vector3 p = player.transform.position - player.transform.forward * 1.2f + player.transform.right * 0.7f;
            c.transform.position = Ground(p);
            c.yaw = player.transform.eulerAngles.y;
            c.transform.rotation = Quaternion.Euler(0f, c.yaw, 0f);
            c.lastPos = c.transform.position;
            Current = c;
            return c;
        }

        static void Kill(GameObject go)
        {
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        void OnDestroy()
        {
            RemoveBasket();
            if (Current == this) Current = null;
        }

        static Vector3 Ground(Vector3 p)
        {
            if (UnityEngine.Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 4f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return p;
        }

        void Update()
        {
            if (player == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            var scooter = player.CurrentScooter;
            if (scooter != null)
            {
                RideInBasket(scooter);
                return;
            }
            if (basket != null) LeaveBasket();

            // a spot a little behind and beside the player
            Transform pt = player.transform;
            Vector3 target = pt.position - pt.forward * 1.15f + pt.right * 0.75f;
            Vector3 to = target - transform.position;
            to.y = 0f;
            float dist = to.magnitude;
            float far = (pt.position - transform.position).magnitude;
            if (far > 28f)
            {
                // lost: comes back running from behind the player
                transform.position = Ground(pt.position - pt.forward * 3f + pt.right * 0.8f);
                lastPos = transform.position;
                return;
            }

            float wanted = dist < 0.35f ? 0f : Mathf.Clamp(dist * 1.6f, species.walkSpeed, species.runSpeed);
            Vector3 step = dist > 0.01f ? to / dist * Mathf.Min(dist, wanted * dt) : Vector3.zero;
            // do not walk into walls
            if (step.sqrMagnitude > 1e-6f && UnityEngine.Physics.SphereCast(transform.position + Vector3.up * 0.25f, 0.12f, step.normalized,
                    out _, step.magnitude + 0.1f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                step = Vector3.zero;
                stuckTimer += dt;
                if (stuckTimer > 2.5f)
                {
                    transform.position = Ground(target);
                    stuckTimer = 0f;
                }
            }
            else stuckTimer = 0f;
            Vector3 next = Ground(transform.position + step);
            transform.position = next;

            // face where it walks, or the player when waiting
            Vector3 face = step.sqrMagnitude > 1e-6f ? step : (pt.position - transform.position);
            face.y = 0f;
            if (face.sqrMagnitude > 1e-4f)
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg, dt * (step.sqrMagnitude > 1e-6f ? 360f : 120f));
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            Vector3 moved = transform.position - lastPos;
            moved.y = 0f;
            anim.speed = moved.magnitude / dt;
            lastPos = transform.position;
            stillTimer = anim.speed < 0.05f ? stillTimer + dt : 0f;
            anim.sit = stillTimer > 2f && species.id != "rabbit";
            anim.happy = far < 3.5f ? 1f : 0.5f;
        }

        // ------------------------------------------------------------------ basket

        /// <summary>Puts the pet in the basket of this scooter right away (editor captures).</summary>
        public void SitInBasket(ScooterController scooter) => RideInBasket(scooter);

        void RideInBasket(ScooterController scooter)
        {
            if (basket == null || basketScooter != scooter) MakeBasket(scooter);
            if (basket == null) return;
            if (transform.parent != basket)
            {
                transform.SetParent(basket, false);
                transform.localPosition = new Vector3(0f, 0.035f, -0.02f);
                transform.localRotation = Quaternion.identity;
                transform.localScale = Vector3.one * species.basketScale;
            }
            anim.speed = 0f;
            anim.sit = true;
            anim.happy = Mathf.Clamp01(0.5f + Mathf.Abs(scooter.SpeedKmh) / 30f);
            lastPos = transform.position;
        }

        void LeaveBasket()
        {
            transform.SetParent(null, true);
            transform.localScale = Vector3.one;
            Transform pt = player.transform;
            transform.position = Ground(pt.position + pt.right * 0.8f + pt.forward * 0.4f);
            yaw = pt.eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            lastPos = transform.position;
            RemoveBasket();
        }

        void RemoveBasket()
        {
            if (basket != null)
            {
                if (transform.parent == basket) transform.SetParent(null, true);
                Kill(basket.gameObject);
            }
            basket = null;
            basketScooter = null;
        }

        /// <summary>Wicker basket on the front of the stem, level with the ground.</summary>
        void MakeBasket(ScooterController scooter)
        {
            RemoveBasket();
            var visuals = scooter.GetComponent<ScooterVisuals>();
            if (visuals == null || visuals.steer == null) return;
            float w = 0.3f + 0.1f * species.basketScale * species.scale, d = 0.24f + 0.08f * species.basketScale * species.scale, h = 0.17f;
            var go = new GameObject("PetBasket");
            go.transform.SetParent(visuals.steer, false);
            go.transform.localPosition = new Vector3(0f, 0.48f, 0.1f + d * 0.5f);
            go.transform.localRotation = Quaternion.Euler(ScooterFactory.RakeDegrees, 0f, 0f);
            var md = new MeshData();
            const float t = 0.018f;
            md.AddBox(new Vector3(0f, t * 0.5f, 0f), new Vector3(w, t, d), Quaternion.identity, new Vector2(4f, 4f));
            md.AddBox(new Vector3(0f, h * 0.5f, d * 0.5f), new Vector3(w, h, t), Quaternion.identity, new Vector2(4f, 4f));
            md.AddBox(new Vector3(0f, h * 0.5f, -d * 0.5f), new Vector3(w, h, t), Quaternion.identity, new Vector2(4f, 4f));
            md.AddBox(new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(t, h, d), Quaternion.identity, new Vector2(4f, 4f));
            md.AddBox(new Vector3(-w * 0.5f, h * 0.5f, 0f), new Vector3(t, h, d), Quaternion.identity, new Vector2(4f, 4f));
            // woven bands
            for (int i = 1; i < 4; i++)
            {
                float y = h * i / 4f;
                md.AddBox(new Vector3(0f, y, d * 0.5f + 0.006f), new Vector3(w + 0.012f, 0.012f, 0.008f), Quaternion.identity, Vector2.one);
                md.AddBox(new Vector3(0f, y, -d * 0.5f - 0.006f), new Vector3(w + 0.012f, 0.012f, 0.008f), Quaternion.identity, Vector2.one);
                md.AddBox(new Vector3(w * 0.5f + 0.006f, y, 0f), new Vector3(0.008f, 0.012f, d + 0.012f), Quaternion.identity, Vector2.one);
                md.AddBox(new Vector3(-w * 0.5f - 0.006f, y, 0f), new Vector3(0.008f, 0.012f, d + 0.012f), Quaternion.identity, Vector2.one);
            }
            md.AddBox(new Vector3(0f, h, 0f), new Vector3(w + 0.03f, 0.022f, d + 0.03f), Quaternion.identity, Vector2.one, BoxFaces.Sides | BoxFaces.PosY);
            var mesh = new GameObject("Wicker");
            mesh.transform.SetParent(go.transform, false);
            mesh.AddComponent<MeshFilter>().sharedMesh = md.ToMesh("PetBasket");
            mesh.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit("basket_wicker", new Color(0.62f, 0.43f, 0.22f), 0.25f);
            var bracket = new MeshData();
            bracket.AddBox(new Vector3(0f, h * 0.55f, -d * 0.5f - 0.04f), new Vector3(0.06f, 0.08f, 0.08f), Quaternion.identity, Vector2.one);
            var br = new GameObject("Bracket");
            br.transform.SetParent(go.transform, false);
            br.AddComponent<MeshFilter>().sharedMesh = bracket.ToMesh("BasketBracket");
            br.AddComponent<MeshRenderer>().sharedMaterial = MaterialLibrary.Lit("basket_bracket", new Color(0.08f, 0.08f, 0.09f), 0.5f, 0.6f);
            basket = go.transform;
            basketScooter = scooter;
        }
    }
}
