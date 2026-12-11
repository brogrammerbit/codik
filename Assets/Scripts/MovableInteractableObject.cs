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

    private Transform _initialParent;
    private Quaternion _initialLocalRotation;
    private Vector3 _initialLocalPos;
    private Sequence _placementTween;
    private Coroutine _fillWait;
    private OilFilling _runningFill;
    private bool _lockedForOil;
    private bool _throwBeforeDocking;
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

        _initialParent = transform.parent;
        _initialLocalRotation = transform.localRotation;
        _initialLocalPos = transform.localPosition;
        _lastKinematic = _rigidbody.isKinematic;

        Deactivate();
        destination.Deactivate();
    }

    private void HandleSelectEntered(SelectEnterEventArgs arg0)
    {
        // The held nozzle must still overlap the filling destination's trigger.
        _collider.enabled = destination != null && destination.Filling != null;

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
        CancelPlacement();
        if (_lockedForOil)
        {
            if (destination != null && destination.Filling != null)
                destination.Filling.ResetFilling();

            transform.SetParent(_initialParent);
            transform.localRotation = _initialLocalRotation;
        }
        UnlockNozzle();
        _isPlaced = false;
        _rigidbody.isKinematic = _lastKinematic;
        transform.localPosition = _initialLocalPos;
        gameObject.SetActive(true);
    }

    public void SetNewDestination(MovableObjectDestination destination)
    {
        CancelPlacement();
        UnlockNozzle();
        _isPlaced = false;
        this.destination = destination;
    }

    public override void Activate()
    {
        gameObject.SetActive(true);
        CancelPlacement();
        UnlockNozzle();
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

        OilFilling filling = targetDestination.Filling;
        if (targetDestination != destination &&
            (filling != null || (destination != null && destination.Filling != null)))
            return;

        if (filling != null)
        {
            if (!interactable.isSelected || filling.IsFilling)
                return;

            if (!filling.isActiveAndEnabled || filling.transform.IsChildOf(targetDestination.transform))
            {
                Debug.LogWarning("Assign Oil Filling to an active object outside the destination marker.", targetDestination);
                return;
            }
        }

        _isPlaced = true;
        if (filling != null)
        {
            _lockedForOil = true;
            _throwBeforeDocking = interactable.throwOnDetach;
            interactable.throwOnDetach = false;
            // Disabling the XR interactable unregisters it and releases all selectors.
            interactable.enabled = false;
            _collider.enabled = false;
        }

        if(highlighter != null)
            highlighter.Deactivate();

        targetDestination.Deactivate();

        _rigidbody.isKinematic = true;

        UpdatePos(other.transform, filling);
    }

    private void UpdatePos(Transform target, OilFilling filling)
    {
        _placementTween = DOTween.Sequence();
        _placementTween.Append(transform.DOMove(target.position, .5f));
        _placementTween.Join(transform.DORotateQuaternion(target.rotation, .5f));
        _placementTween.OnComplete(() =>
        {
            _placementTween = null;
            if (setDestinationsParent)
                transform.SetParent(target.parent);

            if (_lockedForOil && filling == null)
            {
                Activate();
                return;
            }

            if (filling == null || filling.IsFilled)
            {
                onInteract?.Invoke(this);
                return;
            }

            filling.StartFilling();
            if (!filling.IsFilling)
            {
                Debug.LogWarning("Oil filling could not start. Check the filling controller.", this);
                Activate();
                return;
            }

            _runningFill = filling;
            _fillWait = StartCoroutine(WaitForFilling(filling));
        });
    }

    private IEnumerator WaitForFilling(OilFilling filling)
    {
        while (filling != null && filling.IsFilling)
            yield return null;

        _fillWait = null;
        _runningFill = null;
        if (filling != null && filling.IsFilled)
            onInteract?.Invoke(this);
        else
            Activate();
    }

    private void UnlockNozzle()
    {
        if (!_lockedForOil)
            return;

        _lockedForOil = false;
        interactable.throwOnDetach = _throwBeforeDocking;
        interactable.enabled = enabled;
        _collider.enabled = enabled;
    }

    private void CancelPlacement()
    {
        _placementTween?.Kill(false);
        _placementTween = null;
        if (_fillWait != null)
        {
            StopCoroutine(_fillWait);
            _fillWait = null;
        }
        if (_runningFill != null && _runningFill.IsFilling)
            _runningFill.ResetFilling();

        _runningFill = null;
    }

    private void OnDisable()
    {
        CancelPlacement();
    }
}
