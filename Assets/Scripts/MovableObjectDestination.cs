using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

[RequireComponent (typeof(Collider))]
[RequireComponent(typeof(MaterialHighlighter))]
public class MovableObjectDestination : 
    MonoBehaviour, IActivatable
{
    [SerializeField] private MaterialHighlighter highlighter;
    [SerializeField, Min(0.1f)] 
    private float blinkInterval = 0.6f;
    
    [Tooltip("Optional filling controller on an object that stays active when this destination is hidden.")]
    [SerializeField] private OilFilling oilFilling;
    public OilFilling Filling => oilFilling;

    private Collider _collider;
    private MeshRenderer[] _renderers;

    private void Awake()
    {
        _collider = GetComponent<Collider>();
        _renderers = GetComponentsInChildren<MeshRenderer>(true);

        if(highlighter == null)
        {
            TryGetComponent(out highlighter);
        }
    }
    
    public void Activate()
    {
        gameObject.SetActive(true);

        foreach(var renderer in  _renderers)
            renderer.enabled = true;
        
        if(highlighter != null)
        {
            highlighter.Activate();
            highlighter.StartPulse(blinkInterval);
        }
    }

    public void HideHighlight()
    {
        if(highlighter != null)
            highlighter.Deactivate();

        foreach(var renderer in  _renderers)
            renderer.enabled = false;
    }

    public void Deactivate()
    {
        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        if(highlighter != null)
            highlighter.Deactivate();
    }
}
