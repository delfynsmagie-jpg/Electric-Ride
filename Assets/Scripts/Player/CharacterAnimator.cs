using ElectricRide.Scooter;
using UnityEngine;

namespace ElectricRide.Player
{
    /// <summary>
    /// What the player controller drives on any character model: walking speed, riding
    /// state and the scooter being ridden. Implemented by the motion-captured humanoid
    /// (RiderAnimator) and by the procedural fallback (HumanoidAnimator).
    /// </summary>
    public abstract class CharacterAnimator : MonoBehaviour
    {
        public float speed;
        public bool riding;
        /// <summary>Off the ground after a jump (or a step down).</summary>
        public bool airborne;
        public ScooterController scooter;
        [Range(0f, 1f)] public float rideWeight;

        /// <summary>Shows or hides the helmet (worn while riding).</summary>
        public abstract void SetHelmet(bool on);

        /// <summary>Advances the animation; public so edit-mode tools can pose the character.</summary>
        public abstract void Evaluate(float dt);

        /// <summary>Plays the fall and the getting up; returns how long it lasts (s).</summary>
        public virtual float PlayCrash() => 1.2f;
    }
}
