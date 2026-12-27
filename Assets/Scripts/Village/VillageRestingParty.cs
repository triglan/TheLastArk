using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TheLastArk.UI;

namespace TheLastArk.Village
{
    public sealed class VillageRestingParty : MonoBehaviour
    {
        private readonly Dictionary<string, Sprite> artwork = new Dictionary<string, Sprite>();
        private RunManager run;
        private Sprite contactShadow;

        private void Awake()
        {
            foreach (var sprite in Resources.LoadAll<Sprite>("UI/Village/RestingCrew"))
                artwork[sprite.name] = sprite;
            contactShadow = Resources.Load<Sprite>("UI/Village/SeatShadow");
            run = RunManager.Instance;
        }

        private void OnEnable()
        {
            run.PartyFormationChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (run != null) run.PartyFormationChanged -= Refresh;
        }

        private void Refresh()
        {
            foreach (Transform seat in transform)
            {
                seat.gameObject.SetActive(false);
                Destroy(seat.gameObject);
            }
            var ids = run.State.partyDataIDs;
            if (ids.Count == 0)
            {
                AddSeat(run.State.leaderCharacterID, 0, 1);
                return;
            }
            for (int i = 0; i < ids.Count; i++) AddSeat(ids[i], i, ids.Count);
        }

        private void AddSeat(string id, int index, int count)
        {
            if (string.IsNullOrEmpty(id) || !artwork.TryGetValue(id, out var sprite)) return;
            // Stagger the group in depth along the near side of the platform.
            float x = .5f + (index - (count - 1) * .5f) * .21f;
            float y = index % 2 == 0 ? .105f : .063f;
            float height = index % 2 == 0 ? .476f : .516f;
            var seat = ManagementTheme.Rect("SeatedCrew_" + id, transform);
            ManagementTheme.Place(seat, new Vector2(x - .25f, y), new Vector2(x + .25f, y + height));
            var shadow = ManagementTheme.Rect("ContactShadow", seat).gameObject.AddComponent<Image>();
            ManagementTheme.Place(shadow.rectTransform, new Vector2(.13f, -.043f), new Vector2(.9f, .125f));
            shadow.sprite = contactShadow;
            shadow.color = new Color(.16f, .095f, .065f, .53f);
            shadow.raycastTarget = false;
            var actor = ManagementTheme.Rect("CrewArt", seat).gameObject.AddComponent<Image>();
            actor.sprite = sprite;
            actor.preserveAspect = true;
            actor.raycastTarget = false;
            if (index % 2 == 0) seat.SetAsFirstSibling();
        }
    }
}
