using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;
using UnityEngine.SceneManagement;

// 跨场景音频。在进入主菜单前建立，战斗场景另行绑定事件。
// 音频对象在运行时自己建、自己 DontDestroyOnLoad，场景里不用摆任何东西。
// 音效文件放在 Assets/Resources/Audio/SFX/*.wav，BGM 在 Assets/Resources/Audio/BGM/*.wav。
public class BattleAudio : MonoBehaviour
{
    public static BattleAudio Instance { get; private set; }

    [Header("音量")]
    [Range(0f, 1f)] public float sfxVolume = 0.8f;
    [Range(0f, 1f)] public float bgmVolume = 0.32f;

    [Header("变化")]
    [Tooltip("同一个音效每次播放的随机音高偏移，避免连击时听起来像复读机")]
    public float pitchJitter = 0.06f;

    [Header("防叠")]
    [Tooltip("同一个音效在这个时间窗口内只播一次，防止一次结算触发多个伤害时音量爆掉")]
    public float sameClipCooldown = 0.045f;

    private const int SfxSourceCount = 6;

    private AudioSource[] sfxSources;
    private AudioSource bgmSource, previous;
    private readonly Dictionary<string,int> resume=new Dictionary<string,int>();
    private readonly System.Random timbre=new System.Random(2114);
    private float lastHover=-1;
    public void KeySound(bool press)
    {
        if(!press && Time.unscaledTime-lastHover<.65f)return;
        if(!press)lastHover=Time.unscaledTime;
        Play(press?"ui_click":"ui_hover",press?.43f:.10f);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot(){Ensure();}
    void OnDestroy()
    {
        SceneManager.sceneLoaded-=Room;
        if(Instance==this)Instance=null;
    }
    void Room(Scene scene,LoadSceneMode mode)
    {
        switch(scene.name){
            case "CharacterSelectScene":
            case "MainMenu":PlayBgm("atrium");break;
            case "MapScene":PlayBgm(MapScore(),2.1f);break;
            case "CampfireScene":PlayBgm("interlude",2f);break;
            case "ShopScene":PlayBgm("atrium",1.7f);break;
            case "RewardScene":StopBgm(1.45f);break;
            case "FailScene":
                if(GameManager.Instance!=null&&GameManager.Instance.runWon)PlayBgm("rooftop",2f);
                else StopBgm(1.7f);
                break;
        }
    }
    string MapScore()
    {
        int f=MapManager.Instance ? MapManager.Instance.VisitedDepth+1 : 1;
        return f>=18?"atrium":f>=9?"interlude":"passage";
    }

    public void BattleScore(int floor,bool boss,bool elite)
    {
        // Let quiet rooms carry over into some fights. Give chapter bosses their own entrance.
        if(boss)PlayBgm("last_watch",1.35f);
        else if(elite || floor%3==1)PlayBgm("bgm_battle",1.8f);
        else if(floor%3==0)StopBgm(2f);
        else PlayBgm(MapScore(),2f);
    }

    private int nextSource;
    private string currentBgm = "";

    private readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, float> lastPlayTime = new Dictionary<string, float>();

    // 画面里没有音频对象时，用它按需创建
    public static BattleAudio Ensure()
    {
        if (Instance != null) return Instance;
        GameObject go = new GameObject("BattleAudio");
        return go.AddComponent<BattleAudio>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        sfxSources = new AudioSource[SfxSourceCount];
        for (int i = 0; i < SfxSourceCount; i++)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;   // 2D
            src.volume = sfxVolume;
            sfxSources[i] = src;
        }

        bgmSource = gameObject.AddComponent<AudioSource>();
        bgmSource.playOnAwake = false;
        bgmSource.loop = true;
        bgmSource.spatialBlend = 0f;
        bgmSource.volume = bgmVolume;
        previous=gameObject.AddComponent<AudioSource>();
        previous.playOnAwake=false;
        previous.loop=true;
        previous.spatialBlend=0;
        previous.volume=0;
        SceneManager.sceneLoaded+=Room;

        // 设置面板里改过的音量存在 PlayerPrefs 里，进战斗时要以那份为准
        PauseMenu.ApplySavedVolumes();
    }

    // ---------------- 播放 ----------------

    public void Play(string clipName, float volumeScale = 1f) => Voice(clipName,volumeScale,1f,0f);
    void Voice(string clipName,float volumeScale,float pitch,float pan)
    {
        if(sfxVolume<=.001f)return;
        AudioClip clip = LoadClip("Audio/SFX/" + clipName);
        if (clip == null) return;

        float cooldown=clipName=="card_draw"?.65f:clipName=="dial_Opening"?.85f:clipName=="card_play"?.20f:sameClipCooldown;
        if(lastPlayTime.TryGetValue(clipName,out float last) && Time.unscaledTime-last<cooldown)return;
        lastPlayTime[clipName] = Time.unscaledTime;

        AudioSource src = sfxSources[nextSource];
        nextSource = (nextSource + 1) % sfxSources.Length;

        src.panStereo=pan;
        src.pitch = pitch + (float)(timbre.NextDouble() * 2 - 1) * pitchJitter;
        src.volume = Mathf.Clamp01(sfxVolume * volumeScale);
        src.clip = clip;
        src.Play();
    }

    // Each family has a dry impact and alternating accents from the existing foley bank.
    int lastBlade=-1,lastMetal=-1,lastWound=-1;
    int Variant(ref int last) => last=(last+1+timbre.Next(2))%3;
    public void Strike(CardCombat.CardDef card,int amount,bool combo,bool overload)
    {
        if(overload){Voice("hit_heavy",.38f,.76f,.18f);return;}
        bool multi=card!=null && card.HitsPerTick>0;
        bool hammer=card!=null && card.Duration>=3 && !multi;
        if(hammer || combo)
        {
            int v=Variant(ref lastMetal);
            Voice("hit_heavy",.81f,.82f+v*.11f,.17f);
            if(hammer)Voice(v==0?"door":v==1?"enemy_defend":"card_shield",.37f,.71f,.21f);
            return;
        }
        int b=Variant(ref lastBlade);
        if(card!=null && card.GaugeDamagePercent>0)
        {
            Voice("enemy_defend",.42f,1.19f+.15f*b,.22f);
            Voice("hit",.65f,.85f,.12f);
        }
        else
        {
            Voice(amount>=10 && !multi?"hit_heavy":"hit",multi?.50f:.72f,(multi?1.20f:.93f)+.12f*b,.16f);
            if(multi || b==1)Voice(b==0?"card_draw":"card_play",.26f,1.32f,.24f);
        }
    }
    public void Hurt(int lost,bool field)
    {
        int v=Variant(ref lastWound);
        if(field){Voice("hit_player",.35f,1.34f,-.15f);return;}
        Voice("hit_player",.77f,(lost>=15?.69f:.91f)+v*.10f,-.20f);
        if(lost>=15)Voice(v==1?"door":"hit_heavy",.36f,.74f,-.13f);
    }
    public void Shield(bool full)
    {
        int v=Variant(ref lastMetal);
        Voice(full && v==1?"card_shield":"enemy_defend",full?.66f:.42f,(full?1.04f:.72f)+v*.12f,-.16f);
        if(full && v==2)Voice("dial_Parry",.25f,1.2f,-.23f);
    }

    public static bool TickSound { get; private set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void LoadTick() { TickSound = PlayerPrefs.GetInt("Shift.TickSound",0)!=0; }

    public static void ToggleTick()
    {
        TickSound = !TickSound;
        PlayerPrefs.SetInt("Shift.TickSound", TickSound ? 1 : 0);
    }

    public void Signal(WatchCue cue,float gain)
    {
        if (sfxVolume <= .001f || (!TickSound && cue<=WatchCue.Tock)) return;
        if(cue>=WatchCue.Toll && !clipCache.ContainsKey("Audio/SFX/dial_"+cue))
        {
            float[] samples=WatchChime.Samples(cue);
            var bell=AudioClip.Create("dial_"+cue,samples.Length,1,WatchChime.Rate,false);
            bell.SetData(samples,0);
            clipCache["Audio/SFX/dial_"+cue]=bell;
        }
        Play("dial_"+cue,gain);
    }

    public void Knock(float pitch,float gain)
    {
        var doorKnock=LoadClip("Audio/SFX/door");
        if(doorKnock==null)return;
        AudioSource src = sfxSources[nextSource++ % SfxSourceCount];
        nextSource %= SfxSourceCount;
        src.panStereo=0;
        src.pitch = pitch;
        src.volume = Mathf.Clamp01(sfxVolume * gain);
        src.clip = doorKnock;
        src.Play();
    }

    public void PlayBgm(string clipName, float fadeTime = 1.2f)
    {
        if (currentBgm == clipName && bgmSource != null && bgmSource.isPlaying)
        {
            // 前一战结算时音乐淡出了。下一次战斗即使不换曲也要恢复玩家设定的音量。
            bgmSource.DOKill();
            bgmSource.DOFade(bgmVolume,fadeTime).SetUpdate(true);
            return;
        }
        if (bgmSource == null) return;

        AudioClip clip = LoadClip("Audio/BGM/" + clipName);
        if (clip == null) return;

        // 地图、整备和战斗都从上一次离开时继续，短场景也能听到乐曲后段。
        if(!string.IsNullOrEmpty(currentBgm)&&bgmSource.clip && bgmSource.isPlaying)
            resume[currentBgm]=bgmSource.timeSamples;
        previous.DOKill();
        previous.Stop();
        var outgoing=bgmSource;
        bgmSource=previous;
        previous=outgoing;
        outgoing.DOKill();
        if(outgoing.isPlaying)outgoing.DOFade(0,fadeTime).SetUpdate(true).OnComplete(()=>outgoing.Stop());
        currentBgm = clipName;
        bgmSource.DOKill();
        bgmSource.clip = clip;
        if(resume.TryGetValue(clipName,out int pos)&&pos>=0&&pos<clip.samples)
            bgmSource.timeSamples=pos;
        else bgmSource.timeSamples=0;
        bgmSource.volume = 0f;
        bgmSource.Play();
        bgmSource.DOFade(bgmVolume, fadeTime).SetUpdate(true);
    }

    public void StopBgm(float fadeTime = 0.8f)
    {
        if (bgmSource == null || !bgmSource.isPlaying) return;
        if(!string.IsNullOrEmpty(currentBgm))resume[currentBgm]=bgmSource.timeSamples;
        currentBgm = "";
        bgmSource.DOKill();
        var outgoing=bgmSource;
        outgoing.DOFade(0f, fadeTime).SetUpdate(true).OnComplete(() => outgoing.Stop());
    }

    // 结算时把 BGM 压下去，让胜负音效听得清
    public void DuckBgm(float toVolume, float time)
    {
        if (bgmSource == null) return;
        bgmSource.DOKill();
        bgmSource.DOFade(Mathf.Clamp01(toVolume), time).SetUpdate(true);
    }

    public void SetVolumes(float sfx, float bgm)
    {
        float old=sfxVolume;
        sfxVolume = Mathf.Clamp01(sfx);
        bgmVolume = Mathf.Clamp01(bgm);

        for (int i = 0; i < sfxSources.Length; i++)
        {
            if (sfxSources[i] != null && sfxSources[i].isPlaying) sfxSources[i].volume *= old>.001f?sfxVolume/old:0f;
        }

        if (previous!=null && previous.isPlaying) {previous.DOKill();previous.Stop();}
        if (bgmSource != null && currentBgm != "") {bgmSource.DOKill();bgmSource.volume = bgmVolume;}
        if (bgmSource != null && currentBgm == "" && bgmVolume<=0) {bgmSource.DOKill();bgmSource.Stop();}
    }

    private AudioClip LoadClip(string resourcePath)
    {
        if (clipCache.TryGetValue(resourcePath, out AudioClip cached)) return cached;

        AudioClip clip = Resources.Load<AudioClip>(resourcePath);
        clipCache[resourcePath] = clip;

        if (clip == null) Debug.LogWarning("【BattleAudio】找不到音频资源：Resources/" + resourcePath);
        return clip;
    }

    // ---------------- 和战斗事件对接 ----------------

    // BattleSystem 每次进战斗调一次。事件随 BattleSystem 销毁一起回收，不需要手动解绑。
    public void BindBattle(BattleSystem battle)
    {
        if (battle == null) return;

        battle.CardPlayed += OnCardPlayed;
        battle.TurnStarted += OnTurnStarted;
        battle.BattleEnded += OnBattleEnded;
        battle.CardsDrawn += OnCardsDrawn;
    }

    private void OnCardPlayed(CardData card)
    {
        if (card != null && card.kind == CardCombat.CardKind.Time) return;
        if (card == null) { Play("card_play"); return; }

        switch (card.cardType)
        {
            case CardType.Shield:
                Play("card_shield",.4f);
                break;
            case CardType.Heal:
                Play("card_play",.28f);
                break;
            case CardType.Draw:
                Play("card_draw");
                break;
            default:
                Play("card_play",.28f);
                break;
        }

        if (card.energyGain > 0) Play("energy_gain", 0.7f);
    }

    private void OnTurnStarted(int turn)
    {
        if (turn > 1) Play("turn_start", 0.8f);
    }

    private void OnCardsDrawn(int count)
    {
        Play("card_draw", .31f);
    }

    private void OnBattleEnded(bool win)
    {
        if(!win || GameManager.Instance && GameManager.Instance.currentEnemyLevel>=2)Play(win?"win":"lose",.64f);
        else Play("print",.52f);
        DuckBgm(bgmVolume * 0.25f, 0.5f);
    }
}
