using System;
using Cards;
using Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;
//using UnityEngine.EventSystems;

namespace Choices
{
    public class ChoiceUI : MonoBehaviour
    {
        [SerializeField] private Button leftButton;
        [SerializeField] private Button rightButton;
        [SerializeField] private TMP_Text leftText;
        [SerializeField] private TMP_Text rightText;

        public event Action<Choice> OnChoiceSelected;
        public event Action NoChoicesAvailable;

        private Choice leftChoice;
        private Choice rightChoice;

        //test
        public System.Action OnEyeSelected;
        [SerializeField] Button eyeButton;

        //test
        [SerializeField] ChoiceImpactUI impactUI;
        [SerializeField] CardManager cardManager;
        //test

        private InventoryManager inventory;
        private bool inventorySubscribed;

        [Inject]
        public void Construct(InventoryManager inventoryManager)
        {
            inventory = inventoryManager;
        }

        void Awake()
        {
            leftButton.onClick.AddListener(() => Select(leftChoice));
            rightButton.onClick.AddListener(() => Select(rightChoice));
        }

        public void Show(Choice left, Choice right)
        {
            leftChoice = left;
            rightChoice = right;

            leftText.text = left.text;
            rightText.text = right.text;

            gameObject.SetActive(true);
            SubscribeInventory();

            SetupHover(leftButton, left);
            SetupHover(rightButton, right);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            //test
            impactUI.Hide();
            UnsubscribeInventory();
        }

        void Select(Choice choice)
        {
            impactUI.Hide();
            OnChoiceSelected?.Invoke(choice);
        }

        public void Start()
        {
            gameObject.SetActive(false);
            //test
            eyeButton.onClick.AddListener(OnEyeClicked);
        }

        //test
        void OnEyeClicked()
        {
            OnEyeSelected?.Invoke();
        }

        //test
        public void SetChoiceAvailability(bool leftAvailable, bool rightAvailable)
        {
            leftButton.interactable = leftAvailable;
            rightButton.interactable = rightAvailable;
        }

        void SubscribeInventory()
        {
            if (inventory == null || inventorySubscribed) return;

            inventory.OnInventoryChanged += RefreshAvailability;
            inventorySubscribed = true;
        }

        void UnsubscribeInventory()
        {
            if (inventory == null || !inventorySubscribed) return;

            inventory.OnInventoryChanged -= RefreshAvailability;
            inventorySubscribed = false;
        }

        // Пересчёт доступности при изменении инвентаря, пока выбор на экране (например, сборка PortableBase)
        void RefreshAvailability()
        {
            if (leftChoice == null || rightChoice == null || cardManager == null) return;

            bool leftAvailable = cardManager.CanChoose(leftChoice) == CardManager.ChoiceAvailability.Available;
            bool rightAvailable = cardManager.CanChoose(rightChoice) == CardManager.ChoiceAvailability.Available;

            SetChoiceAvailability(leftAvailable, rightAvailable);
            if (!leftAvailable && !rightAvailable) NoChoicesAvailable?.Invoke();
            leftButton.GetComponent<ChoiceHoverHandler>()?.Refresh();
            rightButton.GetComponent<ChoiceHoverHandler>()?.Refresh();
        }

        void OnDestroy()
        {
            UnsubscribeInventory();
        }


        //test
        void SetupHover(Button button, Choice choice)
        {
            /*if (!button.interactable)
        {
            return;
        }*/

            var hover = button.GetComponent<ChoiceHoverHandler>();
            if (hover == null)
                hover = button.gameObject.AddComponent<ChoiceHoverHandler>();
            hover.Init(choice, impactUI, cardManager);
        }
        //test


    }
}
