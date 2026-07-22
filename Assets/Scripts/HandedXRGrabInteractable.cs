using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// XRGrabInteractable that selects attach transform by interactor handedness
/// instead of first/second grab order.
/// </summary>
public class HandedXRGrabInteractable : XRGrabInteractable
{
    [SerializeField] private Transform leftAttachTransform;
    [SerializeField] private Transform rightAttachTransform;

    public Transform LeftAttachTransform
    {
        get => leftAttachTransform;
        set => leftAttachTransform = value;
    }

    public Transform RightAttachTransform
    {
        get => rightAttachTransform;
        set => rightAttachTransform = value;
    }

    public override Transform GetAttachTransform(IXRInteractor interactor)
    {
        if (interactor is XRBaseInteractor baseInteractor)
        {
            switch (baseInteractor.handedness)
            {
                case InteractorHandedness.Left when leftAttachTransform != null:
                    return leftAttachTransform;
                case InteractorHandedness.Right when rightAttachTransform != null:
                    return rightAttachTransform;
            }
        }

        return base.GetAttachTransform(interactor);
    }
}
