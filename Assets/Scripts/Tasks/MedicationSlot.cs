using UnityEngine;

namespace VisualPathologies.Tasks
{
    // Marks something the participant can pick in the medication task: a medicine box or a day of the pill organiser.
    public class MedicationSlot : MonoBehaviour
    {
        public bool isBox;
        public int drug;
        public int doseIndex;
        public int day;
        public Renderer paint;      // part that changes colour when picked (organiser lid)
        public Material baseMaterial;
        public GameObject lid;      // box: the lid with the print, hidden while the box is open
        public GameObject contents; // box: tray with the pills, shown while the box is open
        public bool isPill;         // a pill lying in an open box
        public MedicationSlot owner; // pill: its box
        public Color pillColor;     // box: colour of its pills
    }
}
