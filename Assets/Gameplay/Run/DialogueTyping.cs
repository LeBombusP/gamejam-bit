using System.Collections;
using TMPro;
using UnityEngine;

public static class DialogueTyping
{
    public static IEnumerator Play(TMP_Text dialogue, string[] lines, float lineSeconds, float charactersPerSecond, bool stack = false)
    {
        dialogue.text = string.Empty;
        int shownCount = 0;
        for (int index = 0; index < lines.Length; index++)
        {
            if (index > 0)
                yield return new WaitForSecondsRealtime(lineSeconds);

            dialogue.text = stack ? string.Join("\n", lines, 0, index + 1) : lines[index];
            dialogue.ForceMeshUpdate();
            int characterCount = dialogue.textInfo.characterCount;
            for (float visible = stack ? shownCount : 0f; visible < characterCount; visible += Time.unscaledDeltaTime * charactersPerSecond)
            {
                dialogue.maxVisibleCharacters = (int)visible;
                yield return null;
            }

            dialogue.maxVisibleCharacters = characterCount;
            shownCount = characterCount;
        }
    }
}
