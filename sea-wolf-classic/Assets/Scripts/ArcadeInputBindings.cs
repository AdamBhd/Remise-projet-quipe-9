using System;
using UnityEngine.InputSystem;

/// <summary>
/// Bindings par défaut des actions de la borne : contrôleurs Meta Quest 3 (OpenXR), clavier et manette.
/// Les chemins XR utilisent les « usages » ({Primary2DAxis}, {TriggerButton}...) : ils fonctionnent avec
/// tous les profils de contrôleurs OpenXR (Oculus Touch, Meta Quest Touch Plus / Pro).
/// </summary>
public static class ArcadeInputBindings
{
    /// <summary>Joystick gauche ou droit, stick / croix de manette, flèches ou A-D (Q-D en AZERTY).</summary>
    public static InputAction CreateStickAction(string name)
    {
        var action = new InputAction(name, InputActionType.Value, expectedControlType: "Vector2");
        action.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        action.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
        action.AddBinding("<Gamepad>/leftStick");
        action.AddBinding("<Gamepad>/dpad");
        action.AddCompositeBinding("2DVector")
            .With("up", "<Keyboard>/upArrow")
            .With("down", "<Keyboard>/downArrow")
            .With("left", "<Keyboard>/leftArrow")
            .With("left", "<Keyboard>/a")
            .With("right", "<Keyboard>/rightArrow")
            .With("right", "<Keyboard>/d");
        return action;
    }

    /// <summary>Déplacement dans la salle VR : joystick gauche uniquement, stick gauche de la manette ou flèches.</summary>
    public static InputAction CreateMoveAction()
    {
        var action = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
        action.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
        action.AddBinding("<Gamepad>/leftStick");
        action.AddCompositeBinding("2DVector")
            .With("up", "<Keyboard>/upArrow")
            .With("down", "<Keyboard>/downArrow")
            .With("left", "<Keyboard>/leftArrow")
            .With("right", "<Keyboard>/rightArrow");
        return action;
    }

    /// <summary>Rotation de la borne à placer : joystick droit, stick droit de la manette, touches , et ;.</summary>
    public static InputAction CreateTurnAction()
    {
        var action = new InputAction("Turn", InputActionType.Value, expectedControlType: "Vector2");
        action.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
        action.AddBinding("<Gamepad>/rightStick");
        action.AddCompositeBinding("2DVector")
            .With("left", "<Keyboard>/comma")
            .With("right", "<Keyboard>/semicolon");
        return action;
    }

    /// <summary>Bouton A (manette droite), Entrée / Espace ou bouton Sud de la manette.</summary>
    public static InputAction CreatePlaceAction()
    {
        var action = new InputAction("Place", InputActionType.Button);
        action.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        action.AddBinding("<Keyboard>/enter");
        action.AddBinding("<Keyboard>/space");
        action.AddBinding("<Gamepad>/buttonSouth");
        return action;
    }

    /// <summary>Gâchette (index) de l'une ou l'autre manette, Espace ou bouton Sud de la manette.</summary>
    public static InputAction CreateFireAction()
    {
        var action = new InputAction("Fire", InputActionType.Button);
        action.AddBinding("<XRController>{RightHand}/{TriggerButton}");
        action.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        action.AddBinding("<Keyboard>/space");
        action.AddBinding("<Gamepad>/buttonSouth");
        return action;
    }

    /// <summary>Gâchette gauche, Espace ou bouton Sud de la manette.</summary>
    public static InputAction CreateLeftFireAction()
    {
        var action = new InputAction("LeftFire", InputActionType.Button);
        action.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        action.AddBinding("<Keyboard>/space");
        action.AddBinding("<Gamepad>/buttonSouth");
        return action;
    }

    /// <summary>Gâchette droite uniquement, clic gauche de la souris ou gâchette droite de la manette.</summary>
    public static InputAction CreateRightFireAction()
    {
        var action = new InputAction("RightFire", InputActionType.Button);
        action.AddBinding("<XRController>{RightHand}/{TriggerButton}");
        action.AddBinding("<Mouse>/leftButton");
        action.AddBinding("<Gamepad>/rightTrigger");
        return action;
    }

    /// <summary>Gâchette ou bouton A / X des manettes, Entrée / Espace ou bouton Sud de la manette.</summary>
    public static InputAction CreateConfirmAction()
    {
        var action = new InputAction("Confirm", InputActionType.Button);
        action.AddBinding("<XRController>{RightHand}/{TriggerButton}");
        action.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        action.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        action.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
        action.AddBinding("<Keyboard>/enter");
        action.AddBinding("<Keyboard>/space");
        action.AddBinding("<Gamepad>/buttonSouth");
        return action;
    }

    /// <summary>Retour au choix du mode dans le hub : bouton B (manette droite) ou Y (manette gauche), Retour arrière ou bouton Est de la manette.</summary>
    public static InputAction CreateBackAction()
    {
        var action = new InputAction("Back", InputActionType.Button);
        action.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
        action.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
        action.AddBinding("<Keyboard>/backspace");
        action.AddBinding("<Gamepad>/buttonEast");
        return action;
    }

    /// <summary>Bouton Menu ou Y (manette gauche), B (manette droite), Échap ou Start. Le grip droit est réservé au micro.</summary>
    public static InputAction CreateExitAction()
    {
        var action = new InputAction("Exit", InputActionType.Button);
        action.AddBinding("<XRController>{LeftHand}/{MenuButton}");
        action.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
        action.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
        action.AddBinding("<Keyboard>/escape");
        action.AddBinding("<Gamepad>/start");
        return action;
    }

    /// <summary>
    /// « Appuyez sur une touche » : gâchettes, bouton de prise gauche et A / X des manettes Quest, n'importe quelle
    /// touche du clavier sauf Échap et Retour arrière, clic gauche, bouton Sud et gâchettes de la manette.
    /// Le grip droit reste réservé au micro ; B / Y / Menu restent le retour.
    /// </summary>
    public static InputAction CreateAnyButtonAction()
    {
        var action = new InputAction("AnyButton", InputActionType.Button);
        action.AddBinding("<XRController>{LeftHand}/{TriggerButton}");
        action.AddBinding("<XRController>{RightHand}/{TriggerButton}");
        action.AddBinding("<XRController>{LeftHand}/{GripButton}");
        action.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
        action.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
        // Bind real keyboard keys individually: anyKey also includes Escape / Backspace (return to menu).
        // Layout metadata works even when no keyboard is currently attached (standalone Quest).
        foreach (var control in InputSystem.LoadLayout("Keyboard").controls)
        {
            string key = control.name.ToString();
            if (control.layout != "Key" || key == "escape" || key == "backspace") continue;
            action.AddBinding("<Keyboard>/" + key);
        }
        action.AddBinding("<Mouse>/leftButton");
        action.AddBinding("<Gamepad>/buttonSouth");
        action.AddBinding("<Gamepad>/leftTrigger");
        action.AddBinding("<Gamepad>/rightTrigger");
        return action;
    }

    /// <summary>
    /// Garde l'action configurée dans l'Inspector si elle a des bindings, sinon utilise les bindings par défaut.
    /// </summary>
    public static InputAction OrDefault(InputAction action, Func<InputAction> createDefault)
    {
        return action != null && action.bindings.Count > 0 ? action : createDefault();
    }
}
