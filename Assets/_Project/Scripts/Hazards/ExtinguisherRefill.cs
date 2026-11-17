using PowerCutCrew.Core;
using PowerCutCrew.Net;

namespace PowerCutCrew.Hazards
{
    /// <summary>The hook by the spare-parts crate: with the extinguisher in hand, Interact refills it.</summary>
    public class ExtinguisherRefill : Interactable
    {
        private static Extinguisher Held(NetworkPhysicsItem item) => item != null ? item.GetComponent<Extinguisher>() : null;

        public override string CurrentPromptKey
        {
            get
            {
                Extinguisher e = Held(LocalHolding.Item as NetworkPhysicsItem);
                return e != null && e.Charge01 < 0.999f ? base.CurrentPromptKey : null;
            }
        }

        public override bool IsAvailable(in InteractionContext context) => Held(NetworkPhysicsItem.HeldBy(context.PlayerId)) != null;

        protected override void OnApproved(in InteractionContext context)
        {
            Extinguisher e = Held(NetworkPhysicsItem.HeldBy(context.PlayerId));
            if (e != null) { e.HostRefill(); }
        }
    }
}
