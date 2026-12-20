using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Serialization;

public class PlayerBase : MonoBehaviour
{
    [FormerlySerializedAs("healthBar")]
    [SerializeField]
    public HealthBar HealthBar;

    public delegate void HealthUpdate(float diff);
    public HealthUpdate OnHealthUpdate;

    private float _Health = 10;

    // Start is called before the first frame update
    void Start()
    {
        OnHealthUpdate = UpdateHealth;
    }

    private void UpdateHealth(float diff)
    {
        _Health += diff;
        HealthBar.UpdateHealthBar(diff);
    }
}
