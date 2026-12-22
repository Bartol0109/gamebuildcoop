using System.Collections;
using UnityEngine;

/// A place that holds the portafilter: the fork of the grinder, or the group of the coffee machine.
public class FilterDock : MonoBehaviour
{
    public Transform place;
    [Tooltip("It comes in from the front, this much lower.")]
    public float below = .05f;
    [Tooltip("Degrees it is turned to lock it.")]
    public float twist;

    public Portafilter Filter { get; private set; }
    public bool Moving { get; private set; }

    public void Insert(Portafilter f, bool atOnce = false)
    {
        f.Item.Pin(true);
        if (atOnce) { f.transform.SetPositionAndRotation(place.position, place.rotation); Filter = f; }
        else StartCoroutine(Slide(f));
    }

    IEnumerator Slide(Portafilter f)
    {
        Moving = true;
        Transform t = f.transform;
        Vector3 from = t.position, front = place.position - place.forward * .13f - Vector3.up * below, under = place.position - Vector3.up * below;
        Quaternion turn = t.rotation, open = place.rotation * Quaternion.Euler(0, twist, 0);
        for (float k = 0; k < 1 && f; k += Time.deltaTime / .3f)
        {
            float s = Mathf.SmoothStep(0, 1, k);
            t.SetPositionAndRotation(Vector3.Lerp(Vector3.Lerp(from, front, s), Vector3.Lerp(front, under, s), s), Quaternion.Slerp(turn, open, s));
            yield return null;
        }
        for (float k = 0; k < 1 && f; k += Time.deltaTime / .12f) { t.position = Vector3.Lerp(under, place.position, k); yield return null; }
        for (float k = 0; k < 1 && f && twist != 0; k += Time.deltaTime / .22f) { t.SetPositionAndRotation(place.position, Quaternion.Slerp(open, place.rotation, Mathf.SmoothStep(0, 1, k))); yield return null; }
        Moving = false;
        if (!f) yield break;
        t.SetPositionAndRotation(place.position, place.rotation);
        Filter = f;
        GameAudio.Play(Sfx.Lock, place.position);
    }

    public Portafilter Eject()
    {
        var f = Filter;
        Filter = null;
        if (f) f.Item.Pin(false);
        return f;
    }

    public void GiveTo(PlayerInteractor p)
    {
        if (!p.HandFree) return;
        var f = Eject();
        if (!f) return;
        p.Give(f.Item);
        GameAudio.Play(Sfx.Pick, place.position);
    }
}
