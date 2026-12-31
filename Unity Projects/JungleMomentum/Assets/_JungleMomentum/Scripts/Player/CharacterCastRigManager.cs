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

        public VrmCharacterRig GetRigForCharacterId(string characterId)
        {
            if (castEntries == null || castEntries.Length == 0 || string.IsNullOrEmpty(characterId))
                return null;

            for (int i = 0; i < castEntries.Length; i++)
            {
                CastRigEntry entry = castEntries[i];
                if (entry.rig == null) continue;
                if (string.Equals(entry.characterId, characterId, StringComparison.OrdinalIgnoreCase) ||
                    (entry.profile != null && string.Equals(entry.profile.characterId, characterId, StringComparison.OrdinalIgnoreCase)))
                {
                    return entry.rig;
                }
            }
            return null;
        }

        public VrmCharacterRig ActivateByCharacterId(
            string characterId,
            float yawDeg,
            bool isFirstPerson,
            out CharacterPhysicsProfile matchedProfile)
        {
            matchedProfile = null;
            if (castEntries == null || castEntries.Length == 0)
                return _activeRig;

            string targetId = !string.IsNullOrEmpty(characterId) ? characterId.ToLowerInvariant() : "solana";
            VrmCharacterRig matched = null;

            for (int i = 0; i < castEntries.Length; i++)
            {
                CastRigEntry entry = castEntries[i];
                if (entry.rig == null) continue;

                bool isMatch =
                    string.Equals(entry.characterId, targetId, StringComparison.OrdinalIgnoreCase) ||
                    (entry.profile != null && string.Equals(entry.profile.characterId, targetId, StringComparison.OrdinalIgnoreCase));

                if (isMatch)
                {
                    matched = entry.rig;
                    matchedProfile = entry.profile;
                    break;
                }
            }

            if (matched == null)
                return ActivateForProfile(null, yawDeg, isFirstPerson);

            return ActivateMatchedRig(matched, matchedProfile, yawDeg, isFirstPerson);
        }

        public VrmCharacterRig ActivateForProfile(CharacterPhysicsProfile profile, float yawDeg, bool isFirstPerson)
        {
            if (castEntries == null || castEntries.Length == 0)
                return _activeRig;

            string targetId = profile != null && !string.IsNullOrEmpty(profile.characterId)
                ? profile.characterId.ToLowerInvariant()
                : "solana";

            VrmCharacterRig matched = null;
            CharacterPhysicsProfile matchedEntryProfile = profile;
            for (int i = 0; i < castEntries.Length; i++)
            {
                CastRigEntry entry = castEntries[i];
                if (entry.rig == null) continue;

                bool isMatch =
                    (profile != null && entry.profile == profile) ||
                    string.Equals(entry.characterId, targetId, StringComparison.OrdinalIgnoreCase);

                if (isMatch)
                {
                    matched = entry.rig;
                    if (matchedEntryProfile == null)
                        matchedEntryProfile = entry.profile;
                    break;
                }
            }

            if (matched == null)
            {
                // Fallback to first valid rig
                for (int i = 0; i < castEntries.Length; i++)
                {
                    if (castEntries[i].rig != null)
                    {
                        matched = castEntries[i].rig;
                        if (matchedEntryProfile == null)
                            matchedEntryProfile = castEntries[i].profile;
                        break;
                    }
                }
            }

            return ActivateMatchedRig(matched, matchedEntryProfile, yawDeg, isFirstPerson);
        }

        private VrmCharacterRig ActivateMatchedRig(
            VrmCharacterRig matched,
            CharacterPhysicsProfile profileToApply,
            float yawDeg,
            bool isFirstPerson)
        {
            // Cleanly deactivate all non-matching cast rigs (and any sibling VrmCharacterRig) so zero ghost/double models can appear
            for (int i = 0; i < castEntries.Length; i++)
            {
                VrmCharacterRig rig = castEntries[i].rig;
                if (rig == null || rig == matched) continue;
                DeactivateRigCleanly(rig);
            }

            VrmCharacterRig[] childRigs = GetComponentsInChildren<VrmCharacterRig>(true);
            for (int i = 0; i < childRigs.Length; i++)
            {
                VrmCharacterRig rig = childRigs[i];
                if (rig == null || rig == matched) continue;
                DeactivateRigCleanly(rig);
            }

            bool wasAlreadyActive = matched != null && matched == _activeRig && matched.gameObject.activeSelf;
            _activeRig = matched;

            if (_activeRig != null)
            {
                if (!_activeRig.gameObject.activeSelf)
                    _activeRig.gameObject.SetActive(true);

                if (!wasAlreadyActive)
                    _activeRig.ResetTransientStateOnSwap(yawDeg);

                if (profileToApply != null)
                    _activeRig.ApplyProfile(profileToApply, yawDeg);

                _activeRig.SetFirstPersonHeadHidden(isFirstPerson);
            }

            return _activeRig;
        }

        private static void DeactivateRigCleanly(VrmCharacterRig rig)
        {
            if (rig == null) return;
            if (rig.gameObject.activeSelf)
            {
                rig.SetFirstPersonHeadHidden(false);
                rig.SetWipeoutPoseFrozen(false);
                rig.SetDateScenePose(false);
                rig.gameObject.SetActive(false);
            }
        }
    }
}
