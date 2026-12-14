using System;
using UnityEngine;
using Zenject;

public class QuestionAction : BaseAction
{
    [SerializeField] private QuestionInfo questionInfo;

    public static event Action onQuestionStarted;
    public static event Action onQuestionFinished;

    private QuestionPanel _questionPanel;

    [Inject]
    private void Construct(QuestionPanel questionPanel) =>
        _questionPanel = questionPanel;

    public int MaxMark => questionInfo.MaxMark;
    public int Mark { get; private set; }

    public override void Enter(Action onComplete = null)
    {
        if (_questionPanel == null || questionInfo == null)
        {
            Debug.LogError("[QuestionAction] Missing QuestionPanel or QuestionInfo.", this);
            return;
        }

        bool completed = false;

        Debug.Log($"[QuestionAction] Started: {name}", this);
        NotifyListeners(onQuestionStarted, nameof(onQuestionStarted));

        try
        {
            _questionPanel.transform.position = transform.position;
            _questionPanel.SetQuestion(questionInfo, result =>
            {
                if (completed)
                    return;

                completed = true;
                Mark = result;

                Debug.Log($"[QuestionAction] Answer received: {result}", this);

                // One failing subscriber must not prevent other subscribers
                // (including the hand interaction reset) from running.
                NotifyListeners(onQuestionFinished, nameof(onQuestionFinished));

                Debug.Log("[QuestionAction] Finish listeners processed.", this);

                onComplete?.Invoke();

                Debug.Log("[QuestionAction] Completion callback returned.", this);

                if (next != null)
                {
                    Debug.Log($"[QuestionAction] Enter next: {next.name}", this);
                    next.Enter();
                }
                else
                {
                    Debug.Log("[QuestionAction] No next action assigned.", this);
                }
            });
        }
        catch (Exception exception)
        {
            // If question setup fails, undo the question-mode notification.
            // Never advance the exam without an answer.
            if (!completed)
            {
                completed = true;
                NotifyListeners(onQuestionFinished, nameof(onQuestionFinished));
            }

            Debug.LogException(exception, this);
        }
    }

    private void NotifyListeners(Action listeners, string eventName)
    {
        if (listeners == null)
            return;

        foreach (Action listener in listeners.GetInvocationList())
        {
            try
            {
                listener();
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"[QuestionAction] {eventName} subscriber failed: {listener.Method.Name}",
                    this);
                Debug.LogException(exception, this);
            }
        }
    }
}
