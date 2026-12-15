using System.Collections.Generic;
using UnityEngine;

namespace ElectricRide.Scooter
{
    /// <summary>The variant parts of one built scooter (shown or hidden by <see cref="ScooterLook"/>).</summary>
    public sealed class ScooterPartSlots : MonoBehaviour
    {
        [System.Serializable]
        public struct Entry
        {
            public ScooterParts.Slot slot;
            public int index;
            public GameObject node;
        }

        public List<Entry> entries = new List<Entry>();

        public void Apply(ScooterLook look)
        {
            foreach (var e in entries)
            {
                if (e.node == null) continue;
                int want = look.Part(e.slot);
                // a part the model does not have falls back to the factory one
                if (want != 0 && !Has(e.slot, want)) want = 0;
                e.node.SetActive(e.index == want);
            }
        }

        public bool Has(ScooterParts.Slot slot, int index)
        {
            foreach (var e in entries)
                if (e.slot == slot && e.index == index && e.node != null) return true;
            return false;
        }

        /// <summary>Index shown for a slot right now (-1 when nothing of that slot is built).</summary>
        public int Shown(ScooterParts.Slot slot)
        {
            foreach (var e in entries)
                if (e.slot == slot && e.node != null && e.node.activeSelf) return e.index;
            return slot == ScooterParts.Slot.Rims ? -1 : 0;
        }
    }
}
