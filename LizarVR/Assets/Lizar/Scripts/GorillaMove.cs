using UnityEngine;

namespace Lizar
{
    // Gorilla Tag style arm locomotion: there is no walking stick. Push your hands against the ground,
    // rocks and cliff walls and your body moves the other way; swing and let go to fling yourself.
    // Hands stop at surfaces instead of passing through them. Based on the open-source
    // GorillaLocomotion approach (hand followers that stick to surfaces, averaged body velocity on release).
    public class GorillaMove
    {
        public float maxArmLength = 1.1f;      // metres, in the world (already lizard-sized)
        public float handRadius = 0.05f;
        public float unstickDistance = 0.9f;
        public float velocityLimit = 0.35f;
        public float jumpMultiplier = 1.25f;
        public float maxJumpSpeed = 7.5f;
        public int mask = 1 << Canyon.WorldLayer;

        Vector3 lastL, lastR;
        bool init;
        readonly Vector3[] hist = new Vector3[8]; int hi;
        public Vector3 HandL => lastL;
        public Vector3 HandR => lastR;
        public bool TouchL { get; private set; }
        public bool TouchR { get; private set; }
        public bool Touching => TouchL || TouchR;

        public void Reset(Vector3 l, Vector3 r) { lastL = l; lastR = r; init = true; for (int i = 0; i < hist.Length; i++) hist[i] = Vector3.zero; }

        Vector3 Clamp(Vector3 head, Vector3 hand) { var d = hand - head; return d.magnitude > maxArmLength ? head + d.normalized * maxArmLength : hand; }

        bool Cast(Vector3 from, Vector3 travel, out Vector3 end)
        {
            end = from + travel;
            if (Physics.CheckSphere(from, handRadius * 0.9f, mask, QueryTriggerInteraction.Ignore)) { end = from; return true; }
            float L = travel.magnitude;
            if (L < 1e-5f) return false;
            if (Physics.SphereCast(from, handRadius, travel / L, out var hit, L + 0.01f, mask, QueryTriggerInteraction.Ignore))
            {
                end = from + travel / L * Mathf.Max(0, hit.distance - 0.005f);
                return true;
            }
            return false;
        }

        // Moves the player; returns the world movement it asked the body to make. 'vel' is the body velocity.
        public void Step(CharacterController cc, Transform root, Vector3 head, Vector3 tgtL, Vector3 tgtR, bool armL, bool armR, ref Vector3 vel, float dt)
        {
            if (!init) Reset(tgtL, tgtR);
            Vector3 curL = Clamp(head, tgtL), curR = Clamp(head, tgtR);
            Vector3 push = Vector3.zero; int n = 0;
            Vector3 g = Vector3.down * 2f * 9.8f * dt * dt;
            if (armL && Cast(lastL, curL - lastL + g, out var fl)) { push += (TouchL ? lastL : fl) - curL; n++; }
            if (armR && Cast(lastR, curR - lastR + g, out var fr)) { push += (TouchR ? lastR : fr) - curR; n++; }
            if (n > 0) { push /= n; vel = Vector3.zero; }

            Vector3 before = root.position;
            if (push.sqrMagnitude > 0) cc.Move(push);
            Vector3 moved = root.position - before;
            curL += moved; curR += moved;

            TouchL = armL && Cast(lastL, curL - lastL, out var el); lastL = TouchL ? el : curL;
            TouchR = armR && Cast(lastR, curR - lastR, out var er); lastR = TouchR ? er : curR;
            if ((lastL - curL).magnitude > unstickDistance) { lastL = curL; TouchL = false; }
            if ((lastR - curR).magnitude > unstickDistance) { lastR = curR; TouchR = false; }

            hist[hi] = moved / Mathf.Max(dt, 1e-4f); hi = (hi + 1) % hist.Length;
            if (Touching)
            {
                Vector3 avg = Vector3.zero; foreach (var h in hist) avg += h; avg /= hist.Length;
                if (avg.magnitude > velocityLimit) vel = Vector3.ClampMagnitude(avg * jumpMultiplier, maxJumpSpeed);
            }
        }
    }
}
