using UnityEngine;

namespace VisualPathologies.Tasks
{
    // Marks an object on the table. Added by tasks to everything they spawn.
    public class TaskItem : MonoBehaviour
    {
        public PropKind kind;
        public bool isTarget;
        public bool Found { get; set; }
    }
}
