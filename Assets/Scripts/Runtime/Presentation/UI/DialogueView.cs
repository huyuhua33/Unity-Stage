using TMPro;
using UnityEngine;

namespace OverMyDeadBody
{
    [DisallowMultipleComponent]
    public sealed class DialogueView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup group;
        [SerializeField] private TMP_Text body;
        [SerializeField] private TMP_Text speaker;
        [SerializeField] private GameObject continueIndicator;
        [SerializeField, Min(0f)] private float charactersPerSecond = 32f;

        private float visibleCharacters;
        private int pageEnd;
        private bool showing;
        public TMP_Text Body => body;
        public bool IsRevealed => showing && body.maxVisibleCharacters >= pageEnd;
        public bool HasNextPage => showing && body.pageToDisplay < body.textInfo.pageCount;

        private void Awake() => Hide();

        private void Update()
        {
            if (!showing) return;
            if (!IsRevealed)
            {
                visibleCharacters += Time.unscaledDeltaTime * charactersPerSecond;
                body.maxVisibleCharacters = charactersPerSecond <= 0f ? pageEnd :
                    Mathf.Min(pageEnd, Mathf.FloorToInt(visibleCharacters));
            }
            if (continueIndicator != null) continueIndicator.SetActive(IsRevealed);
        }

        public void Show(string name, string text)
        {
            showing = true;
            group.alpha = 1f;
            group.interactable = group.blocksRaycasts = false;
            speaker.text = name ?? string.Empty;
            speaker.gameObject.SetActive(!string.IsNullOrWhiteSpace(name));
            body.text = text ?? string.Empty;
            body.pageToDisplay = 1;
            body.maxVisibleCharacters = int.MaxValue;
            body.ForceMeshUpdate();
            BeginPage();
        }

        private void BeginPage()
        {
            int page = Mathf.Clamp(body.pageToDisplay - 1, 0, Mathf.Max(0, body.textInfo.pageCount - 1));
            visibleCharacters = body.textInfo.characterCount == 0 ? 0 : body.textInfo.pageInfo[page].firstCharacterIndex;
            pageEnd = body.textInfo.characterCount == 0 ? 0 : body.textInfo.pageInfo[page].lastCharacterIndex + 1;
            body.maxVisibleCharacters = (int)visibleCharacters;
            if (continueIndicator != null) continueIndicator.SetActive(false);
        }

        // true means the complete line, including every page, has been read.
        public bool Advance()
        {
            if (!IsRevealed)
            {
                body.maxVisibleCharacters = pageEnd;
                visibleCharacters = pageEnd;
                return false;
            }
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
