using UnityEngine;

namespace TheLastArk.UI
{
    public sealed class TrainCarArtwork : ScriptableObject
    {
        [SerializeField] private Sprite locomotive;
        [SerializeField] private Sprite carriage;
        [SerializeField] private Sprite expansion;

        public Sprite For(TheLastArk.Data.TrainCarType type)
        {
            if (type == TheLastArk.Data.TrainCarType.Nexus) return locomotive;
            return type == TheLastArk.Data.TrainCarType.Optional ? expansion : carriage;
        }
    }
}
