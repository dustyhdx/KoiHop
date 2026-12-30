using System;
using UnityEngine;
using JungleMomentum.Data;

namespace JungleMomentum.Player
{
    [Serializable]
    public struct CastRigEntry
    {
        public string characterId;
        public CharacterPhysicsProfile profile;
        public VrmCharacterRig rig;
    }

    /// <summary>
    /// Manages live [1-4] VRM 1.0 cast switching on JunglePlayer so swapping between Solana, Kora,
    /// Vexa, and Lumi activates the matching VRM 1.0 model, accessories, SpringBones, and profile cleanly.
    /// </summary>
    public class CharacterCastRigManager : MonoBehaviour
    {
        [SerializeField] private CastRigEntry[] castEntries = Array.Empty<CastRigEntry>();

        private VrmCharacterRig _activeRig;

        public VrmCharacterRig ActiveRig => _activeRig;
        public CastRigEntry[] Entries => castEntries;

        public void Configure(CastRigEntry[] entries)
        {
            castEntries = entries ?? Array.Empty<CastRigEntry>();
        }

        public VrmCharacterRig ActivateForProfile(CharacterPhysicsProfile profile, float yawDeg, bool isFirstPerson)
        {
            if (castEntries == null || castEntries.Length == 0)
                return _activeRig;

            string targetId = profile != null && !string.IsNullOrEmpty(profile.characterId)
                ? profile.characterId.ToLowerInvariant()
                : "solana";

            VrmCharacterRig matched = null;
            for (int i = 0; i < castEntries.Length; i++)
            {
                CastRigEntry entry = castEntries[i];
                if (entry.rig == null) continue;

                bool isMatch =
                    (profile != null && entry.profile == profile) ||
                    string.Equals(entry.characterId, targetId, StringComparison.OrdinalIgnoreCase);

                entry.rig.gameObject.SetActive(isMatch);
                if (isMatch)
                    matched = entry.rig;
            }

            if (matched == null)
            {
                // Fallback to first valid rig
                for (int i = 0; i < castEntries.Length; i++)
                {
                    if (castEntries[i].rig != null)
                    {
                        castEntries[i].rig.gameObject.SetActive(true);
                        matched = castEntries[i].rig;
                        break;
                    }
                }
            }

            _activeRig = matched;
            if (_activeRig != null)
            {
                if (profile != null)
                    _activeRig.ApplyProfile(profile, yawDeg);
                _activeRig.SetFirstPersonHeadHidden(isFirstPerson);
            }

            return _activeRig;
        }
    }
}
