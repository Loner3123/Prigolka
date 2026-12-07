using UnityEngine;
using AshenCrown.Core;

namespace AshenCrown.Audio
{
    /// <summary>
    /// Управляет музыкой каждой локации, боёв, 3 фаз финального босса и звуковыми эффектами (SFX).
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Источники звука")]
        public AudioSource bgmSource;
        public AudioSource sfxSource;

        [Header("Музыка меню и локаций (BGM)")]
        public AudioClip menuMusic;
        public AudioClip[] exploreMusicByLoc; // 0..3 -> Loc 1..4
        public AudioClip[] battleMusicByLoc;  // 0..3 -> Loc 1..4
        public AudioClip[] bossMusicByLoc;    // 0..2 -> Loc 1..3
        public AudioClip[] boss4PhaseMusic;   // 0..2 -> Phase 1..3

        [Header("Звуковые эффекты (SFX)")]
        public AudioClip sfxAttack;
        public AudioClip sfxEnemyHit;
        public AudioClip sfxDismember;
        public AudioClip sfxHeal;
        public AudioClip sfxEncounter;
        public AudioClip sfxChest;
        public AudioClip sfxLevelUp;
        public AudioClip sfxVictory;
        public AudioClip sfxGameOver;
        public AudioClip sfxMenuCursor;
        public AudioClip sfxMenuConfirm;
        public AudioClip sfxShot;
        public AudioClip sfxGuard;
        public AudioClip sfxEquip;
        public AudioClip sfxFire;
        public AudioClip sfxDark;
        public AudioClip sfxCrit;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
                bgmSource.loop = true;
                bgmSource.volume = 0.45f;
            }
            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.loop = false;
                sfxSource.volume = 0.78f;
            }
        }

        public void PlayMusic(AudioClip clip)
        {
            if (bgmSource == null || clip == null) return;
            if (bgmSource.clip == clip && bgmSource.isPlaying) return;
            bgmSource.clip = clip;
            bgmSource.Play();
        }

        public void PlayMenuMusic() => PlayMusic(menuMusic);

        public void PlayExploreMusic()
        {
            int loc = GameSession.Instance != null ? GameSession.Instance.currentLocationIndex : 1;
            PlayExploreMusic(loc);
        }

        public void PlayExploreMusic(int locIndex)
        {
            int idx = Mathf.Clamp(locIndex - 1, 0, exploreMusicByLoc != null ? exploreMusicByLoc.Length - 1 : 0);
            if (exploreMusicByLoc != null && idx < exploreMusicByLoc.Length)
            {
                PlayMusic(exploreMusicByLoc[idx]);
            }
        }

        public void PlayBattleMusic(int locIndex = 1)
        {
            int idx = Mathf.Clamp(locIndex - 1, 0, battleMusicByLoc != null ? battleMusicByLoc.Length - 1 : 0);
            if (battleMusicByLoc != null && idx < battleMusicByLoc.Length)
            {
                PlayMusic(battleMusicByLoc[idx]);
            }
        }

        public void PlayBossMusic(int locIndex = 1, int phase = 1)
        {
            if (locIndex == 4 && boss4PhaseMusic != null && boss4PhaseMusic.Length > 0)
            {
                int pIdx = Mathf.Clamp(phase - 1, 0, boss4PhaseMusic.Length - 1);
                PlayMusic(boss4PhaseMusic[pIdx]);
                return;
            }

            int idx = Mathf.Clamp(locIndex - 1, 0, bossMusicByLoc != null ? bossMusicByLoc.Length - 1 : 0);
            if (bossMusicByLoc != null && idx < bossMusicByLoc.Length)
            {
                PlayMusic(bossMusicByLoc[idx]);
            }
        }

        public void PlaySFX(AudioClip clip)
        {
            if (sfxSource != null && clip != null)
            {
                sfxSource.PlayOneShot(clip);
            }
        }

        public void PlayMenuCursor() => PlaySFX(sfxMenuCursor);
        public void PlayMenuConfirm() => PlaySFX(sfxMenuConfirm);
        public void PlayShot() => PlaySFX(sfxShot);
        public void PlayGuard() => PlaySFX(sfxGuard);
        public void PlayEquip() => PlaySFX(sfxEquip);
        public void PlayFire() => PlaySFX(sfxFire);
        public void PlayDark() => PlaySFX(sfxDark);
        public void PlayCrit() => PlaySFX(sfxCrit);
    }
}
