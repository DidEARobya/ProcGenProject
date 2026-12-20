using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

public class HealthBar : MonoBehaviour
{
    [FormerlySerializedAs("healthFill")]
    [SerializeField]
    public Image HealthFill;

    private void Start()
    {
        HealthFill.fillAmount = 1;
    }
    public void UpdateHealthBar(float difference)
    {
        HealthFill.fillAmount += difference / 10;
    }
}
