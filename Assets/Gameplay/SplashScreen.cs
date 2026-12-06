using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class SplashScreen : MonoBehaviour
{
    [SerializeField] private Texture2D logo;
    [SerializeField] private Font font;
    [SerializeField] private string teamName = "Obiad Na Hasioku";
    [SerializeField] private string nextSceneName = "MainMenu";
    [SerializeField] private float durationSeconds = 3f;
    [SerializeField] private float fadeOutSeconds = 1f;
    [SerializeField] private int logoPixelScale = 4;
    [SerializeField] private int fontSize = 128;

    private GUIStyle labelStyle;

    private float FadeOutStartSeconds => durationSeconds - fadeOutSeconds;

    private void Update()
    {
        if (Time.time >= durationSeconds) SceneManager.LoadScene(nextSceneName);
    }

    private void OnGUI()
    {
        GUI.color = new Color(1f, 1f, 1f, Mathf.InverseLerp(durationSeconds, FadeOutStartSeconds, Time.time));
        var logoSizePixels = logo.width * logoPixelScale;
        var logoRect = new Rect((Screen.width - logoSizePixels) / 2, (Screen.height - logoSizePixels) / 2 - fontSize, logoSizePixels, logoSizePixels);
        GUI.DrawTexture(logoRect, logo, ScaleMode.StretchToFill);
        labelStyle ??= new GUIStyle(GUI.skin.label) { font = font, fontSize = fontSize, alignment = TextAnchor.UpperCenter };
        GUI.Label(new Rect(0f, logoRect.yMax, Screen.width, fontSize * 2f), teamName, labelStyle);
    }
}
