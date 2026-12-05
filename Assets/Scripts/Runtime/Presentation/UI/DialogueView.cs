using TMPro;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class DialogueView : MonoBehaviour
    {
        [System.Serializable]
        private struct IllustrationFrame
        {
            public Sprite sprite;
            public float time;
        }

        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text body;
        [SerializeField] private TMP_Text speaker;
        [SerializeField] private GameObject continueIndicator;
        [SerializeField, Min(0f)] private float charactersPerSecond = 32f;
        [SerializeField] private UnityEngine.UI.Image illustration;
        [SerializeField] private IllustrationFrame[] illustrationFrames = System.Array.Empty<IllustrationFrame>();
        [SerializeField] private float illustrationDuration;

        private float visibleCharacters;
        private float illustrationTime;
        private int[] revealBeats;
        private int nextBeat;
        private float beatInterval, beatRemaining;
        private int pageEnd, blipAt;
        private bool showing;
        private bool showContinueIndicator;
        private string promptTemplate;
        private const int CharactersPerBlip = 2;
        public TMP_Text Body => body;
        public bool IsRevealed => showing && body.maxVisibleCharacters >= pageEnd;
        public bool HasNextPage => showing && body.pageToDisplay < body.textInfo.pageCount;

        private void Awake() => Hide();
        private void OnEnable() => ControlPrompts.Changed += RefreshPrompt;
        private void OnDisable() => ControlPrompts.Changed -= RefreshPrompt;

        private void RefreshPrompt()
        {
            if (!showing || promptTemplate == null) return;
            bool revealed = IsRevealed;
            body.text = ControlPrompts.Resolve(promptTemplate);
            body.ForceMeshUpdate();
            int page = Mathf.Clamp(body.pageToDisplay, 1, Mathf.Max(1, body.textInfo.pageCount));
            body.pageToDisplay = page;
            pageEnd = body.textInfo.characterCount == 0 ? 0 : body.textInfo.pageInfo[page - 1].lastCharacterIndex + 1;
            visibleCharacters = revealed ? pageEnd : Mathf.Min(visibleCharacters, pageEnd);
            body.maxVisibleCharacters = (int)visibleCharacters;
        }

        private void Update()
        {
            if (!showing || SimpleGameMenu.BlocksGameplayInput) return;
            UpdateIllustration(Time.unscaledDeltaTime);
            if (!IsRevealed)
            {
                if (revealBeats != null && nextBeat < revealBeats.Length)
                {
                    beatRemaining -= Time.unscaledDeltaTime;
                    if (beatRemaining <= 0f) RevealBeat();
                }
                else
                {
                    visibleCharacters += Time.unscaledDeltaTime * charactersPerSecond;
                    body.maxVisibleCharacters = charactersPerSecond <= 0f ? pageEnd :
                        Mathf.Min(pageEnd, Mathf.FloorToInt(visibleCharacters));
                }
            }
            if (continueIndicator != null) continueIndicator.SetActive(showContinueIndicator && IsRevealed);
            Blip();
        }

        private void UpdateIllustration(float deltaTime)
        {
            if (illustration == null || illustrationFrames.Length == 0 || illustrationDuration <= 0f) return;
            illustrationTime = Mathf.Repeat(illustrationTime + deltaTime, illustrationDuration);
            int frame = illustrationFrames.Length - 1;
            while (frame > 0 && illustrationFrames[frame].time > illustrationTime) frame--;
            illustration.sprite = illustrationFrames[frame].sprite;
        }

        // A soft tick every couple of characters while the text types out; punctuation and spaces stay quiet.
        private void Blip()
        {
            int shown = Mathf.Min(pageEnd, body.maxVisibleCharacters);
            if (shown < blipAt + CharactersPerBlip) { if (shown < blipAt) blipAt = shown; return; }
            blipAt = shown;
            var info = body.textInfo;
            char c = shown > 0 && shown - 1 < info.characterCount ? info.characterInfo[shown - 1].character : ' ';
            if (!char.IsWhiteSpace(c) && !char.IsPunctuation(c)) GameSfx.Play("talk");
        }

        public void Show(string name, string text, int[] beats = null, float secondsBetweenBeats = 0f, bool showContinue = true)
        {
            showing = true;
            showContinueIndicator = showContinue;
            illustrationTime = 0f;
            UpdateIllustration(0f);
            revealBeats = beats;
            nextBeat = 0;
            beatInterval = secondsBetweenBeats;
            beatRemaining = 0f;
            group.alpha = 1f;
            group.interactable = group.blocksRaycasts = false;
            speaker.text = name ?? string.Empty;
            speaker.gameObject.SetActive(!string.IsNullOrWhiteSpace(name));
            promptTemplate = text?.Contains("{key:") == true ? text : null;
            body.text = ControlPrompts.Resolve(text) ?? string.Empty;
            body.pageToDisplay = 1;
            body.maxVisibleCharacters = int.MaxValue;
            body.ForceMeshUpdate();
            BeginPage();
            if (revealBeats != null && revealBeats.Length > 0) RevealBeat();
        }

        private void RevealBeat()
        {
            visibleCharacters = Mathf.Min(pageEnd, visibleCharacters + revealBeats[nextBeat++]);
            body.maxVisibleCharacters = (int)visibleCharacters;
            beatRemaining += beatInterval;
        }

        private void BeginPage()
        {
            int page = Mathf.Clamp(body.pageToDisplay - 1, 0, Mathf.Max(0, body.textInfo.pageCount - 1));
            visibleCharacters = body.textInfo.characterCount == 0 ? 0 : body.textInfo.pageInfo[page].firstCharacterIndex;
            pageEnd = body.textInfo.characterCount == 0 ? 0 : body.textInfo.pageInfo[page].lastCharacterIndex + 1;
            body.maxVisibleCharacters = (int)visibleCharacters;
            blipAt = (int)visibleCharacters;
            if (continueIndicator != null) continueIndicator.SetActive(false);
        }

        // true means the complete line, including every page, has been read.
        public bool Advance()
        {
            if (!IsRevealed)
            {
                if (revealBeats != null && nextBeat < revealBeats.Length) return false;
                body.maxVisibleCharacters = pageEnd;
                visibleCharacters = pageEnd;
                blipAt = pageEnd; // Skipping to the end makes no burst of ticks.
                return false;
            }
            GameSfx.Play("talk.next");
            if (HasNextPage)
            {
                body.pageToDisplay++;
                BeginPage();
                return false;
            }
            return true;
        }

        public void Hide()
        {
            showing = false;
            if (group != null) group.alpha = 0f;
            if (continueIndicator != null) continueIndicator.SetActive(false);
        }
    }
}
