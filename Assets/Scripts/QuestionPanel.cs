using DG.Tweening;
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

public class QuestionPanel : MonoBehaviour
{
    [SerializeField] private List<UIAnswerItem> items;
    [SerializeField] private Button checkButton;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private float hideDelay = 1f;
    [SerializeField] private bool needShakeItems = true;

    [SerializeField] private float maxHeightFromInitPos = 1f;

    private Camera _mainCamera;
    private StepManager _stepManager;

    private Action<int> _onComplete;
    private QuestionInfo _question;
    private Vector3 _initPos;
    private int _lastSelectedItem = -1;

    private Tween _panelTween;
    private bool _questionOpen;
    private bool _closing;

    [Inject]
    private void Construct(Camera camera, StepManager stepManager)
    {
        _stepManager = stepManager;
        _mainCamera = camera;
    }

    private void Awake()
    {
        items.ForEach(item => item.SetCallback(SelectAnswer));
        checkButton.onClick.AddListener(CheckAnswer);
        _stepManager.OnStepFinished += HideImmediately;
        _initPos = transform.position;
    }

    private void Start()
    {
        // The panel may have been opened before its first Start call.
        if (!_questionOpen)
            HideImmediately();
    }

    private void Update()
    {
        TrackPosition();
        TrackRotation();
    }

    public void SetQuestion(QuestionInfo question, Action<int> onComplete)
    {
        StopTransition();

        _question = question;
        _onComplete = onComplete;
        _questionOpen = true;
        _closing = false;
        _lastSelectedItem = -1;

        _initPos = transform.position;
        titleText.text = question.QuestionTitle;
        InitItems();

        gameObject.SetActive(true);
        Show();
    }

    private void TrackRotation()
    {
        var targetPos = _mainCamera.transform.position;
        targetPos.y = transform.position.y;
        var dir = targetPos - transform.position;

        if (dir.sqrMagnitude > 0.000001f)
            transform.forward = dir;
    }

    private void TrackPosition() =>
        transform.position = new Vector3(_initPos.x, GetYPos(), _initPos.z);

    private float GetYPos() =>
        Mathf.Clamp(_mainCamera.transform.position.y,
            _initPos.y, _initPos.y + maxHeightFromInitPos);

    private void InitItems()
    {
        items.ForEach(item => item.Hide());

        if (needShakeItems)
            _question.ShakeItems();

        for (int i = 0; i < _question.Answers.Count; i++)
            items[i].Show(_question.Answers[i]);
    }

    private void SelectAnswer(int answer)
    {
        if (!_questionOpen || _closing || !canvasGroup.interactable ||
            answer < 0 || answer >= _question.Answers.Count ||
            answer >= items.Count)
            return;

        if (_lastSelectedItem >= 0)
            items[_lastSelectedItem].SetUnselected();

        _lastSelectedItem = answer;
        items[answer].SetSelected();
    }

    private void CheckAnswer()
    {
        if (!_questionOpen || _closing || !canvasGroup.interactable ||
            _lastSelectedItem < 0 || _lastSelectedItem >= items.Count ||
            _lastSelectedItem >= _question.Answers.Count)
            return;

        var item = items[_lastSelectedItem];

        if (item.IsAnswered)
            return;

        if (!_question.CheckAnswer(item.Value))
        {
            item.SetAnswered(false);
            return;
        }

        // Preserve the original scoring: calculate before marking correct.
        int result = GetResult();

        _closing = true;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        item.SetAnswered();
        Hide(result);
    }

    private void Show()
    {
        StopTransition();

        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        _panelTween = canvasGroup.DOFade(1f, 0.5f)
            .OnComplete(() =>
            {
                _panelTween = null;
                if (!_questionOpen || _closing)
                    return;

                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            });
    }

    private void Hide(int result)
    {
        StopTransition();

        _panelTween = DOTween.Sequence()
            .AppendInterval(Mathf.Max(0f, hideDelay))
            .Append(canvasGroup.DOFade(0f, 0.5f))
            .OnComplete(() =>
            {
                _panelTween = null;

                // Capture and clear the old callback before the next question.
                var callback = _onComplete;
                HideImmediately();

                Debug.Log("[QuestionPanel] Closed; invoking completion.", this);

                // Must be last: this can synchronously open another question.
                callback?.Invoke(result);
            });
    }

    private void StopTransition()
    {
        var tween = _panelTween;
        _panelTween = null;
        tween?.Kill(false);
    }

    private void ClearQuestion()
    {
        StopTransition();

        _onComplete = null;
        _question = null;
        _questionOpen = false;
        _closing = false;
        _lastSelectedItem = -1;

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }
    }

    private void HideImmediately()
    {
        ClearQuestion();
        gameObject.SetActive(false);
    }

    private int GetResult()
    {
        var result = items.Where(item => item.IsAnswered is false).Count();
        return result == 1 ? 0 : result;
    }

    private void OnDisable()
    {
        ClearQuestion();
    }

    private void OnDestroy()
    {
        StopTransition();

        if (_stepManager != null)
            _stepManager.OnStepFinished -= HideImmediately;

        if (checkButton != null)
            checkButton.onClick.RemoveListener(CheckAnswer);
    }
}
