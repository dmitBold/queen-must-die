using Cards;
using UnityEngine;
using UnityEngine.EventSystems;
using static Cards.CardManager;

namespace Choices
{
    public class ChoiceHoverHandler : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler
    {
        Choice choice;
        ChoiceImpactUI impactUI;
        CardManager cardManager;
        bool hovered;

        public void Init(Choice choice, ChoiceImpactUI impactUI, CardManager cardManager)
        {
            this.choice = choice;
            this.impactUI = impactUI;
            this.cardManager = cardManager;
            Refresh();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            Refresh();
        }

        public void Refresh()
        {
            if (hovered && choice != null)
                impactUI.Show(choice, cardManager.CanChoose(choice) == ChoiceAvailability.Available);
        }

        void OnDisable()
        {
            if (hovered && impactUI != null) impactUI.HideAnimated(choice);
            hovered = false;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            impactUI.HideAnimated(choice);
        }
    }
}
