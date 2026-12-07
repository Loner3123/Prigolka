using UnityEngine;

namespace AshenCrown.Audio
{
    /// <summary>
    /// Управляет фоновой музыкой (BGM) и звуковыми эффектами (SFX) через два AudioSource.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Источники звука")]
        public AudioSource bgmSource;
        public AudioSource sfxSource;

        [Header("Музыкальные темы (BGM)")]
        public AudioClip menuMusic;
        public AudioClip exploreMusic;
        public AudioClip battleMusic;
        public AudioClip bossMusic;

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
                sfxSource.volume = 0.7f;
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
        public void PlayExploreMusic() => PlayMusic(exploreMusic);
        public void PlayBattleMusic() => PlayMusic(battleMusic);
        public void PlayBossMusic() => PlayMusic(bossMusic);

        public void PlaySFX(AudioClip clip)
        {
            if (sfxSource != null && clip != null)
            {
                sfxSource.PlayOneShot(clip);
            }
        }
    }
}
