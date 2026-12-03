using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Choix du mode au lancement du jeu : réalité mixte (la borne dans la pièce réelle) ou réalité virtuelle
/// (la borne dans une salle d'arcade). Panneau affiché devant le joueur ; joystick gauche / droite pour choisir,
/// A / X ou gâchette pour valider (flèches et Entrée au clavier).
/// </summary>
public class HubModeMenu : MonoBehaviour
{
    [Tooltip("Distance du panneau devant les yeux, en mètres")]
    [SerializeField] private float distance = 1.3f;

    [Tooltip("Écart (degrés) entre le regard et le panneau au-delà duquel le panneau revient devant le joueur")]
    [SerializeField] private float followAngle = 25f;

    [Tooltip("Vitesse à laquelle le panneau revient devant le joueur")]
    [SerializeField] private float followSpeed = 4f;

    [Tooltip("Inclinaison du joystick nécessaire pour changer de choix")]
    [SerializeField, Range(0.2f, 1f)] private float navigateThreshold = 0.6f;

    [Header("Entrées")]
    [Tooltip("Choix : joysticks, stick / croix de manette ou flèches. Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction navigateAction = new InputAction("Navigate", InputActionType.Value, expectedControlType: "Vector2");

    [Tooltip("Validation : gâchette ou A / X, Entrée / Espace. Sans binding, les bindings par défaut sont utilisés.")]
    [SerializeField] private InputAction confirmAction = new InputAction("Confirm", InputActionType.Button);

    private static readonly Vector2 PanelSize = new Vector2(1100f, 600f);
    private static readonly Vector2 CardSize = new Vector2(470f, 330f);

    private readonly Image[] cardFrames = new Image[2];
    private readonly Image[] cardGlows = new Image[2];
    private readonly Image[] cardPortholes = new Image[2];
    private readonly RectTransform[] cards = new RectTransform[2];
    private RectTransform panel;
    private int selected;
    private bool isFollowing;

    private void Awake()
    {
        navigateAction = ArcadeInputBindings.OrDefault(navigateAction, () => ArcadeInputBindings.CreateStickAction("Navigate"));
        confirmAction = ArcadeInputBindings.OrDefault(confirmAction, ArcadeInputBindings.CreateConfirmAction);
    }

    private void OnDestroy()
    {
        if (panel != null) Destroy(panel.gameObject);
    }

    /// <summary>Affiche le panneau devant la tête du joueur et attend son choix. Le panneau suit le regard.</summary>
    public IEnumerator Choose(Transform head, Action<HubMode.Kind> onChosen)
    {
        if (panel == null) Build();
        FollowHead(head, true);
        panel.gameObject.SetActive(true);
        selected = 0;
        Refresh();

        navigateAction.Enable();
        confirmAction.Enable();
        bool stickCentered = false;
        while (true)
        {
            FollowHead(head, false);
            Refresh();

            float x =navigateAction.ReadValue<Vector2>().x;
            if (Mathf.Abs(x) < navigateThreshold * 0.5f)
            {
                stickCentered = true;
            }
            else if (stickCentered && Mathf.Abs(x) >= navigateThreshold)
            {
                stickCentered = false;
                selected = x > 0f ? 1 : 0;
                Refresh();
            }

            if (confirmAction.WasPressedThisFrame()) break;
            yield return null;
        }
        navigateAction.Disable();
        confirmAction.Disable();

        panel.gameObject.SetActive(false);
        onChosen?.Invoke(selected == 0 ? HubMode.Kind.MixedReality : HubMode.Kind.VirtualReality);
    }

    // Devant le regard, à hauteur des yeux, tourné vers le joueur. Le panneau reste en place tant que le joueur le
    // regarde à peu près, et revient en douceur devant lui sinon : la pose du casque n'est pas toujours connue au
    // premier affichage (démarrage, recentrage), et le joueur peut regarder ailleurs à l'ouverture du jeu.
    private void FollowHead(Transform head, bool snap)
    {
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
        forward.Normalize();
        Vector3 targetPosition = head.position + forward * distance;
        Quaternion targetRotation = Quaternion.LookRotation(forward, Vector3.up);

        Vector3 toPanel = Vector3.ProjectOnPlane(panel.position - head.position, Vector3.up);
        float angle = toPanel.sqrMagnitude < 0.0001f ? 180f : Vector3.Angle(forward, toPanel);
        // Grand saut (pose du casque qui arrive, recentrage) : le panneau y va directement
        if (snap || angle > 90f)
        {
            panel.SetPositionAndRotation(targetPosition, targetRotation);
            isFollowing = false;
            return;
        }

        if (angle > followAngle || Vector3.Distance(panel.position, targetPosition) > 0.3f * distance) isFollowing = true;
        if (!isFollowing) return;

        float t = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
        panel.SetPositionAndRotation(Vector3.Lerp(panel.position, targetPosition, t),
            Quaternion.Slerp(panel.rotation, targetRotation, t));
        if (Vector3.Distance(panel.position, targetPosition) < 0.01f) isFollowing = false;
    }

    // Carte choisie : cadre cyan qui pulse, halo et léger agrandissement ; l'autre reste dans la pénombre
    private void Refresh()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3.2f);
        for (int i = 0; i < cards.Length; i++)
        {
            bool focused = i == selected;
            cardFrames[i].color = focused ? Color.Lerp(OceanUI.Hull, OceanUI.HullBright, pulse) : OceanUI.Dim;
            cardPortholes[i].color = focused ? OceanUI.HullBright : OceanUI.Dim;
            cardGlows[i].color = new Color(OceanUI.HullBright.r, OceanUI.HullBright.g, OceanUI.HullBright.b, focused ? 0.2f + 0.12f * pulse : 0f);
            float scale = Mathf.Lerp(cards[i].localScale.x, focused ? 1.05f : 0.95f, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
            cards[i].localScale = Vector3.one * scale;
        }
    }

    private void Build()
    {
        panel = HubUI.CreateCanvas("Choix du mode", null, PanelSize, 50);

        // Halo, cadre lumineux puis eau profonde animée (bulles, sonar)
        OceanUI.NewImage(panel, "Halo", OceanUI.Glow, new Color(OceanUI.HullBright.r, OceanUI.HullBright.g, OceanUI.HullBright.b, 0.22f),
            Vector2.zero, Vector2.one, new Vector2(-130f, -130f), new Vector2(130f, 130f));
        OceanUI.Round(OceanUI.NewImage(panel, "Contour", OceanUI.Rounded, OceanUI.Hull,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), 54f);
        OceanBackdrop water = OceanUI.AddBackdrop(panel, 50f, true, 28, false);
        var waterRect = (RectTransform)water.transform;
        waterRect.offsetMin = new Vector2(5f, 5f);
        waterRect.offsetMax = new Vector2(-5f, -5f);

        var brand = HubUI.CreateText("Marque", panel, 24f, OceanUI.TextDim, 0.9f, 0.97f, 30f, TextAlignmentOptions.Center);
        brand.characterSpacing = 16f;
        brand.text = "SEA WOLF ARCADE";
        var title = HubUI.CreateText("Titre", panel, 52f, OceanUI.Text, 0.79f, 0.91f, 30f, TextAlignmentOptions.Center);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 3f;
        title.text = Loc.Tr("Choisissez votre expérience");
        OceanUI.NewImage(panel, "Ligne", OceanUI.Gradient, new Color(OceanUI.HullBright.r, OceanUI.HullBright.g, OceanUI.HullBright.b, 0.8f),
            new Vector2(0.25f, 0.785f), new Vector2(0.75f, 0.785f), new Vector2(0f, -1.5f), new Vector2(0f, 1.5f)).sprite = null;

        cards[0] = BuildCard(0, -260f, "RÉALITÉ MIXTE",
            "La borne apparaît dans votre pièce.\nVisez un endroit dégagé avec la manette droite et posez-la avec A, " +
            "puis marchez jusqu'à elle.", true);
        cards[1] = BuildCard(1, 260f, "RÉALITÉ VIRTUELLE",
            "La borne vous attend dans une salle d'arcade.\nDéplacez-vous avec le joystick gauche.", false);

        Image pill = OceanUI.NewImage(panel, "Aide fond", OceanUI.Rounded, new Color(OceanUI.Deep.r, OceanUI.Deep.g, OceanUI.Deep.b, 0.85f),
            new Vector2(0.15f, 0.03f), new Vector2(0.85f, 0.115f), Vector2.zero, Vector2.zero);
        OceanUI.Round(pill, 34f);
        var help = HubUI.CreateText("Aide", panel, 28f, OceanUI.Text, 0.03f, 0.115f, 30f, TextAlignmentOptions.Center);
        help.text = Loc.Tr("Joystick gauche / droite : choisir     A : valider");

        panel.gameObject.SetActive(false);
    }

    private RectTransform BuildCard(int index, float x, string heading, string description, bool mixed)
    {
        var cardObject = new GameObject("Carte " + heading, typeof(RectTransform));
        var card = (RectTransform)cardObject.transform;
        card.SetParent(panel, false);
        card.sizeDelta = CardSize;
        card.anchoredPosition = new Vector2(x, -35f);

        cardGlows[index] = OceanUI.NewImage(card, "Halo", OceanUI.Glow, Color.clear, Vector2.zero, Vector2.one,
            new Vector2(-90f, -90f), new Vector2(90f, 90f));
        cardFrames[index] = OceanUI.Round(OceanUI.NewImage(card, "Contour", OceanUI.Rounded, OceanUI.Dim,
            Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), 40f);
        OceanUI.Round(OceanUI.NewImage(card, "Fond", OceanUI.Rounded, new Color(0.01f, 0.1f, 0.18f, 0.96f),
            Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f)), 36f);

        // Hublot orné d'un casque ; vagues en réalité mixte (la mer entre dans la pièce), bulles en réalité virtuelle
        Image ring = OceanUI.NewImage(card, "Hublot", OceanUI.Rounded, OceanUI.Dim, new Vector2(132f, 132f), new Vector2(0f, 82f));
        OceanUI.Round(ring, 66f);
        cardPortholes[index] = ring;
        OceanUI.Round(OceanUI.NewImage(card, "Hublot eau", OceanUI.Rounded, OceanUI.Deep, new Vector2(116f, 116f), new Vector2(0f, 82f)), 58f);
        OceanUI.Round(OceanUI.NewImage(card, "Casque", OceanUI.Rounded, OceanUI.Foam, new Vector2(84f, 42f), new Vector2(0f, 84f)), 18f);
        for (int lens = -1; lens <= 1; lens += 2)
        {
            OceanUI.Round(OceanUI.NewImage(card, "Lentille", OceanUI.Rounded, OceanUI.Abyss, new Vector2(22f, 22f), new Vector2(lens * 18f, 84f)), 11f);
        }
        if (mixed)
        {
            for (int i = 0; i < 3; i++)
            {
                OceanUI.Round(OceanUI.NewImage(card, "Vague", OceanUI.Rounded, OceanUI.Cyan, new Vector2(54f - i * 12f, 5f), new Vector2(0f, 56f - i * 8f)), 2.5f);
            }
        }
        else
        {
            OceanUI.NewImage(card, "Bulle", OceanUI.Dot, OceanUI.Cyan, new Vector2(14f, 14f), new Vector2(34f, 120f));
            OceanUI.NewImage(card, "Bulle", OceanUI.Dot, OceanUI.Foam, new Vector2(9f, 9f), new Vector2(46f, 134f));
            OceanUI.NewImage(card, "Bulle", OceanUI.Dot, OceanUI.Cyan, new Vector2(7f, 7f), new Vector2(26f, 138f));
        }

        var headingText = HubUI.CreateText("Titre", card, 34f, OceanUI.Text, 0.4f, 0.54f, 20f, TextAlignmentOptions.Center);
        headingText.fontStyle = FontStyles.Bold;
        headingText.characterSpacing = 3f;
        headingText.text = Loc.Tr(heading);

        var descriptionText = HubUI.CreateText("Description", card, 25f, OceanUI.TextDim, 0.06f, 0.4f, 28f, TextAlignmentOptions.Top);
        descriptionText.text = Loc.Tr(description);
        return card;
    }
}
