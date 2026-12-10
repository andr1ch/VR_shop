using UnityEngine;
using UnityEngine.UI;

public sealed class StoreVolumeSettings : MonoBehaviour
{
    [SerializeField] private Slider volume;
    [SerializeField] private Text value;
    private const string Preference = "FreshCart.MasterVolume";
    private void Awake() { volume.onValueChanged.AddListener(Apply); }
    private void OnEnable()
    {
        float saved = PlayerPrefs.GetFloat(Preference, 1f);
        volume.SetValueWithoutNotify(saved);
        AudioListener.volume = saved;
        UpdateLabel(saved);
    }
    private void Apply(float amount)
    {
        AudioListener.volume = amount;
        PlayerPrefs.SetFloat(Preference, amount);
        UpdateLabel(amount);
    }
    private void UpdateLabel(float amount) { if (value != null) value.text = Mathf.RoundToInt(amount * 100) + " %"; }
    private void OnDisable() => PlayerPrefs.Save();
}
