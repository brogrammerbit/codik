using DG.Tweening;
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Content.Interaction;
using UnityEngine.XR.Interaction.Toolkit;

[RequireComponent(typeof(XRGrabInteractable))]
[RequireComponent(typeof(MaterialHighlighter))]
public class MovableInteractableObject : BaseInteractableObject
{
    [SerializeField] private MovableObjectDestination destination;
    [SerializeField] private Key key;
    [SerializeField] private bool throwOnDetach;
    [SerializeField] private bool setDestinationsParent;
    [SerializeField] private bool freezeOnRelease = false;

    public override event Action<BaseInteractableObject> onInteract;

    private XRGrabInteractable interactable;
    private Collider _collider;
    private Rigidbody _rigidbody;
    private MaterialHighlighter highlighter;

    private Vector3 _initialLocalPos;
    private bool _isPlaced;
    private bool _lastKinematic;

    private void Awake()
    {
        TryGetComponent(out highlighter);
        
        _collider = GetComponent<Collider>();
        _rigidbody = GetComponent<Rigidbody>();

        interactable = GetComponent<XRGrabInteractable>();
        if(freezeOnRelease)
        {
            interactable.throwOnDetach = false;
            interactable.forceGravityOnDetach = false;
            _rigidbody.useGravity = false;
        }
        interactable.selectEntered.AddListener(HandleSelectEntered);
        interactable.selectExited.AddListener(HandleSelectExited);

        _initialLocalPos = transform.localPosition;
        _lastKinematic = _rigidbody.isKinematic;

        Deactivate();
        destination.Deactivate();
    }

    private void HandleSelectEntered(SelectEnterEventArgs arg0)
    {
        _collider.enabled = false;

        if(_isPlaced)
            return;

        if(highlighter != null)
            highlighter.Deactivate();

        destination.Activate();
    }

    private void HandleSelectExited(SelectExitEventArgs arg0)
    {
        if(!isActiveAndEnabled || interactable.isSelected)
            return;

        _collider.enabled = true;

        if(_isPlaced)
        {
            _rigidbody.isKinematic = true;
            return;
        }

        _rigidbody.isKinematic =
            freezeOnRelease || !throwOnDetach;

        destination.HideHighlight();
        
        if(highlighter != null)
            highlighter.Activate();
    }


    public void ResetMovable()
    {
        _isPlaced = false;
        _rigidbody.isKinematic = _lastKinematic;
        transform.localPosition = _initialLocalPos;
        gameObject.SetActive(true);
    }

    public void SetNewDestination(MovableObjectDestination destination)
    {
        _isPlaced = false;
        this.destination = destination;
    }

    public override void Activate()
    {
        gameObject.SetActive(true);
        _isPlaced = false;
        destination.Deactivate();
        interactable.enabled = true;
        enabled = true;
        _collider.enabled = true;
        _rigidbody.isKinematic = _lastKinematic;

        if(highlighter != null)
            highlighter.Activate();
    }

    public override void Deactivate()
    {
        enabled = false;
        interactable.enabled = false;
        
        _collider.enabled = false;
        _rigidbody.isKinematic = true;
        
        if(highlighter != null)
            highlighter.Deactivate();
        
        if(destination != null)
            destination.Deactivate();
    }

    private void OnTriggerEnter(Collider other)
    {
        if(_isPlaced || !isActiveAndEnabled)
            return;

        if(!other.TryGetComponent<MovableObjectDestination>(
               out var targetDestination))
            return;

        if(targetDestination.TryGetComponent<IKeychain>(
               out var keychain))
        {
            if(!keychain.Contains(key))
                return;
        }

        _isPlaced = true;

        if(highlighter != null)
            highlighter.Deactivate();

        targetDestination.Deactivate();

        _rigidbody.isKinematic = true;

        UpdatePos(other.transform);
    }

    private void UpdatePos(Transform target)
    {
        transform.DOMove(target.position, .5f);
        transform.DORotateQuaternion(target.rotation, .5f)
            .OnKill(() =>
            {
                if(setDestinationsParent)
                    transform.SetParent(target.parent);
                onInteract?.Invoke(this);
            });
    }
}
