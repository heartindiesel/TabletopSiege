using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Serialization;
using UnityEngine.UI;
using UnityEngine.XR;

public sealed class HandMenu : MonoBehaviour
{
    [Serializable]
    public struct PriceSlot
    {
        public Image icon;
        public TMP_Text amount;
    }

    [Serializable]
    public struct Card
    {
        public PriceSlot[] slots;
    }

    private enum BuildingTab
    {
        Structures = 1,
        Defense,
        Farm
    }

    [Serializable]
    private struct BuildingOffer
    {
        public Building prefab;
        public BuildingTab tab;
        public string title;
        [TextArea] public string description;
        public Sprite icon;
        public ResourceCost price;
    }

    [Serializable]
    private struct UnitOffer
    {
        public Unit prefab;
        public string title;
        [TextArea] public string description;
        public Sprite icon;
    }

    [Serializable]
    private struct BuildingCard
    {
        public Button button;
        public TMP_Text title;
        public Image icon;
        public Card price;
    }

    private struct CatalogItem
    {
        public string title;
        public string description;
        public Sprite icon;
        public ResourceCost price;
        public IDamageable prefab;
        public int trainingIndex;
    }

    [SerializeField] private GameObject menu;
    [SerializeField] private GameObject[] constructionButtons;
    [SerializeField] private GameObject emptyTabMessage;
    [SerializeField] private BuildingPlacement placement;

    [Header("Hand Anchor")]
    [SerializeField] private TrackedPoseDriver leftController;
    [SerializeField] private TrackedPoseDriver leftPalm;
    [SerializeField, Min(0f), Tooltip("Gap from the hand to the bottom of the panel, in meters.")]
    private float heightAboveHand = 0.10f;
    [SerializeField] private float horizontalOffset = 0.035f;

    [Header("Catalog")]
    [SerializeField] private GameObject[] screens = Array.Empty<GameObject>();
    [SerializeField] private UnitTraining training;
    [SerializeField] private ResourceBank bank;
    [SerializeField] private TMP_Text message;
    [SerializeField] private TMP_Text[] resourceAmounts = Array.Empty<TMP_Text>();
    [SerializeField] private Sprite[] resourceIcons = Array.Empty<Sprite>();
    [SerializeField] private BuildingOffer[] buildingsForSale = Array.Empty<BuildingOffer>();
    [SerializeField, FormerlySerializedAs("workerOffers"), FormerlySerializedAs("farmWorkers")]
    private UnitOffer[] unitOffers = Array.Empty<UnitOffer>();

    [Header("Building Catalog View")]
    [SerializeField] private RectTransform buildingRow;
    [SerializeField] private BuildingCard[] buildingViews = Array.Empty<BuildingCard>();
    [SerializeField] private Button previousPage;
    [SerializeField] private Button nextPage;
    [SerializeField] private PurchaseDetails purchaseDetails;

    private InputAction toggle;
    private InputAction cancel;
    private RectTransform panel;
    private Vector3 controllerMenuPosition;
    private Quaternion controllerMenuRotation;
    private Vector3 controllerMenuScale;
    private bool controllerMenuOpen;
    private readonly List<CatalogItem> tabOffers = new List<CatalogItem>();
    private int page;
    private int selectedOffer = -1;
    private bool showingUnits;

    private bool HasHandAnchor => leftController || leftPalm;

    private void Awake()
    {
        toggle = new InputAction("Hand menu", InputActionType.Button, "<XRController>{LeftHand}/primaryButton");
        cancel = new InputAction("Cancel construction", InputActionType.Button, "<XRController>{RightHand}/secondaryButton");
        if (menu)
        {
            panel = menu.GetComponent<RectTransform>();
            controllerMenuPosition = panel.localPosition;
            controllerMenuRotation = panel.localRotation;
            controllerMenuScale = panel.localScale;
            menu.SetActive(false);
        }
    }

    private void OnEnable()
    {
        toggle.Enable();
        cancel.Enable();
        if (bank) bank.ResourcesChanged += RefreshBalances;
    }

    private void OnDisable()
    {
        toggle.Disable();
        cancel.Disable();
        if (bank) bank.ResourcesChanged -= RefreshBalances;
        if (menu && HasHandAnchor) menu.SetActive(false);
    }

    private void Start()
    {
        RefreshBalances();
        for (int i = 0; i < buildingViews.Length; i++)
        {
            int slot = i;
            buildingViews[i].button.onClick.AddListener(() => SelectOffer(slot));
        }
        if (previousPage) previousPage.onClick.AddListener(() => ChangePage(-1));
        if (nextPage) nextPage.onClick.AddListener(() => ChangePage(1));
        if (purchaseDetails) purchaseDetails.ConfirmButton.onClick.AddListener(ConfirmOffer);
        if (screens.Length > 0) OpenTab(0);
    }

    private void OnDestroy()
    {
        toggle.Dispose();
        cancel.Dispose();
    }

    private void Update()
    {
        if (menu && toggle.WasPressedThisFrame())
        {
            if (!HasHandAnchor) menu.SetActive(!menu.activeSelf);
            else if (leftController && leftController.isActiveAndEnabled) controllerMenuOpen = !controllerMenuOpen;
        }
        if (placement && cancel.WasPressedThisFrame())
        {
            placement.Cancel();
            RefreshPurchaseAvailability();
        }
    }

    private void LateUpdate()
    {
        if (!menu) return;

        if (leftController && leftController.isActiveAndEnabled)
        {
            if (panel.parent != leftController.transform)
            {
                panel.SetParent(leftController.transform, false);
                panel.SetLocalPositionAndRotation(controllerMenuPosition, controllerMenuRotation);
                panel.localScale = controllerMenuScale;
            }

            menu.SetActive(controllerMenuOpen && IsTracked(leftController, InputTrackingState.Position));
            return;
        }

        Camera playerCamera = Camera.main;
        if (!playerCamera)
        {
            if (HasHandAnchor) menu.SetActive(false);
            return;
        }

        Transform view = playerCamera.transform;
        if (HasHandAnchor)
        {
            menu.SetActive(FollowPalm(view));
            return;
        }

        if (menu.activeSelf)
        {
            Vector3 direction = menu.transform.position - view.position;
            if (direction.sqrMagnitude > 0.0001f)
            {
                menu.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }
        }
    }

    private bool FollowPalm(Transform view)
    {
        if (!IsTracked(leftPalm, InputTrackingState.Position | InputTrackingState.Rotation))
        {
            return false;
        }

        Transform anchor = leftPalm.transform;
        // В XRI ладонь смотрит вдоль локальной оси −Y.
        float palmThreshold = menu.activeInHierarchy && panel.parent == anchor ? 0.35f : 0.55f;
        if (Vector3.Dot(-anchor.up, (view.position - anchor.position).normalized) < palmThreshold)
            return false;

        if (panel.parent != anchor) panel.SetParent(anchor, true);
        float bottomToPivot = -panel.rect.yMin * Mathf.Abs(panel.lossyScale.y);
        Vector3 position = anchor.position + view.up * (heightAboveHand + bottomToPivot) +
                           view.right * horizontalOffset;
        panel.SetPositionAndRotation(position, view.rotation);
        return true;
    }

    private static bool IsTracked(TrackedPoseDriver pose, InputTrackingState required)
    {
        if (!pose || !pose.isActiveAndEnabled)
        {
            return false;
        }

        InputAction tracking = pose.trackingStateInput.action;
        return tracking != null && ((InputTrackingState)tracking.ReadValue<int>() & required) == required;
    }

    public void ShowConstruction()
    {
        foreach (GameObject button in constructionButtons)
        {
            if (button) button.SetActive(true);
        }
        if (emptyTabMessage) emptyTabMessage.SetActive(false);
    }

    public void ShowOther()
    {
        foreach (GameObject button in constructionButtons)
        {
            if (button) button.SetActive(false);
        }
        if (emptyTabMessage) emptyTabMessage.SetActive(true);
    }

    public void OpenTab(int index)
    {
        if (index < 0 || index >= screens.Length)
        {
            return;
        }

        if (placement) placement.Cancel();
        for (int i = 0; i < screens.Length; i++)
        {
            screens[i].SetActive(i == index);
        }

        showingUnits = index == 0;
        if (!buildingRow || buildingViews.Length == 0)
        {
            SetMessage(index == 0 ? string.Empty : "Choose a building");
            return;
        }

        tabOffers.Clear();
        if (showingUnits)
        {
            if (training) AddUnitOffers();
        }
        else
        {
            foreach (BuildingOffer offer in buildingsForSale)
            {
                if (placement && offer.prefab && (int)offer.tab == index)
                {
                    tabOffers.Add(new CatalogItem
                    {
                        title = string.IsNullOrWhiteSpace(offer.title) ? offer.prefab.name : offer.title,
                        description = offer.description,
                        icon = offer.icon,
                        price = offer.price,
                        prefab = offer.prefab
                    });
                }
            }
        }

        page = 0;
        RefreshPage();
    }

    private void AddUnitOffers()
    {
        foreach (UnitOffer offer in unitOffers)
        {
            int trainingIndex = training.FindOffer(offer.prefab);
            if (trainingIndex < 0)
            {
                continue;
            }

            tabOffers.Add(new CatalogItem
            {
                title = string.IsNullOrWhiteSpace(offer.title) ? offer.prefab.name : offer.title,
                description = offer.description,
                icon = offer.icon,
                price = training.GetPrice(trainingIndex),
                prefab = offer.prefab,
                trainingIndex = trainingIndex
            });
        }
    }

    private void ChangePage(int direction)
    {
        int next = page + direction;
        if (next < 0 || next * buildingViews.Length >= tabOffers.Count)
        {
            return;
        }

        if (placement) placement.Cancel();
        page = next;
        RefreshPage();
    }

    private void RefreshPage()
    {
        int first = page * buildingViews.Length;
        for (int i = 0; i < buildingViews.Length; i++)
        {
            BuildingCard view = buildingViews[i];
            int index = first + i;
            bool hasOffer = index < tabOffers.Count;
            view.button.gameObject.SetActive(hasOffer);
            if (!hasOffer)
            {
                continue;
            }

            CatalogItem offer = tabOffers[index];
            view.title.text = offer.title;
            view.icon.sprite = offer.icon;
            view.icon.enabled = offer.icon;
            SetPrice(view.price, offer.price);
        }

        if (previousPage) previousPage.gameObject.SetActive(page > 0);
        if (nextPage) nextPage.gameObject.SetActive(first + buildingViews.Length < tabOffers.Count);
        if (showingUnits)
        {
            SetMessage(string.Empty);
        }
        else
        {
            SetMessage(tabOffers.Count > 0 ? "Choose a building" : "No buildings available");
        }

        ShowOffer(first < tabOffers.Count ? first : -1);
    }

    private void SelectOffer(int slot)
    {
        int index = page * buildingViews.Length + slot;
        if (index >= tabOffers.Count) return;

        if (!purchaseDetails)
        {
            Purchase(tabOffers[index]);
            return;
        }

        if (selectedOffer != index && !showingUnits && placement) placement.Cancel();
        ShowOffer(index);
    }

    private void ShowOffer(int index)
    {
        selectedOffer = index;
        if (!purchaseDetails) return;
        purchaseDetails.gameObject.SetActive(index >= 0);
        if (index < 0) return;

        CatalogItem offer = tabOffers[index];
        purchaseDetails.Show(offer.title, offer.description, offer.icon, offer.prefab);
        SetPrice(purchaseDetails.Price, offer.price);
        RefreshPurchaseAvailability();
    }

    private void ConfirmOffer()
    {
        if (selectedOffer < 0 || selectedOffer >= tabOffers.Count) return;
        CatalogItem offer = tabOffers[selectedOffer];
        if (bank && !bank.CanAfford(offer.price))
        {
            SetMessage(BuildingPlacement.InsufficientResourcesMessage);
            return;
        }
        Purchase(offer);
    }

    private void Purchase(CatalogItem offer)
    {
        if (offer.prefab is Building building)
        {
            placement.SelectBuilding(building, offer.price);
        }
        else
        {
            TrainUnit(offer.trainingIndex);
        }
    }

    public void TrainUnit(int index)
    {
        if (training) SetMessage(training.Train(index));
    }

    private void RefreshBalances()
    {
        if (!bank)
        {
            return;
        }

        for (int i = 0; i < resourceAmounts.Length; i++)
        {
            resourceAmounts[i].text = bank.GetAmount(ResourceBank.Types[i]).ToString();
        }

        RefreshPurchaseAvailability();
    }

    private void RefreshPurchaseAvailability()
    {
        if (!purchaseDetails || selectedOffer < 0 || selectedOffer >= tabOffers.Count) return;

        CatalogItem offer = tabOffers[selectedOffer];
        bool canAfford = !bank || bank.CanAfford(offer.price);
        purchaseDetails.ConfirmButton.interactable = canAfford;
        if (offer.prefab is not Building) return;

        if (!canAfford) SetMessage(BuildingPlacement.InsufficientResourcesMessage);
        else if (message && message.text == BuildingPlacement.InsufficientResourcesMessage)
            SetMessage("Choose a building");
    }

    private void SetPrice(Card card, ResourceCost cost)
    {
        int slotIndex = 0;
        foreach (ResourceType type in ResourceBank.Types)
        {
            int amount = cost.GetAmount(type);
            if (amount <= 0 || slotIndex >= card.slots.Length)
            {
                continue;
            }
            PriceSlot slot = card.slots[slotIndex++];
            slot.amount.text = amount.ToString();
            slot.icon.sprite = resourceIcons[(int)type];
            slot.amount.transform.parent.gameObject.SetActive(true);
        }

        for (; slotIndex < card.slots.Length; slotIndex++)
        {
            card.slots[slotIndex].amount.transform.parent.gameObject.SetActive(false);
        }
    }

    private void SetMessage(string text)
    {
        if (message) message.text = text;
    }
}
