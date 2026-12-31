using UnityEngine;
using UnityEngine.Events;

namespace Mod
{
    public class Mod
    {
        public static void Main()
        {
            string[] ids = { "twilight", "rarity", "pinkie_pie", "rainbow_dash", "fluttershy", "applejack", "sweetie" };
            string[] names = { "Twilight pony", "Rarity pony", "Pinkie Pie pony", "Rainbow Dash pony", "Fluttershy pony", "Applejack pony", "Sweetie Belle pony" };
            for (int i = 0; i < ids.Length; i++) Add(ids[i], names[i], false);
            Add("pinkie_pie", "It", true);
        }

        static void Add(string id, string name, bool cursed)
        {
            ModAPI.Register(new Modification()
            {
                OriginalItem = ModAPI.FindSpawnable("Brick"),
                NameOverride = name,
                NameToOrderByOverride = "zzpony " + name,
                DescriptionOverride = cursed ? "Don't look away." : "Pony. F: make a sound.",
                CategoryOverride = ModAPI.FindCategory("Entities"),
                ThumbnailOverride = ModAPI.LoadSprite(id + ".png"),
                AfterSpawn = Instance =>
                {
                    Instance.GetComponent<SpriteRenderer>().sprite = ModAPI.LoadSprite(id + ".png");
                    Instance.FixColliders();
                    Instance.GetComponent<Rigidbody2D>().mass = 4f;

                    Pony pony = Instance.AddComponent<Pony>();
                    pony.Init(ModAPI.LoadSound(id + ".wav"));
                    if (cursed) pony.Curse();

                    bool isTeleporter = id == "twilight" || id == "rarity";
                    pony.canTeleport = isTeleporter;

                    if (isTeleporter)
                    {
                        Sprite[] teleport = new Sprite[9];
                        for (int i = 0; i < teleport.Length; i++)
                            teleport[i] = ModAPI.LoadSprite("tp_" + id + i + ".png");
                        pony.teleportFrames = teleport;

                        AudioSource whoosh = Instance.AddComponent<AudioSource>();
                        whoosh.clip = ModAPI.LoadSound("magic.wav");
                        whoosh.spatialBlend = 0f;
                        Global.main.AddAudioSource(whoosh);
                        pony.teleportSound = whoosh;
                    }

                    if (id == "twilight" || id == "rarity" || id == "sweetie")
                    {
                        Sprite[] aura = new Sprite[46];
                        for (int i = 0; i < aura.Length; i++) aura[i] = ModAPI.LoadSprite("aura_" + id + i + ".png");
                        pony.AddHorn(aura, id == "twilight" ? new Vector2(8.3f, 6f) : id == "sweetie" ? new Vector2(11.5f, 6f) : new Vector2(12.8f, 6f));
                    }

                    Instance.GetComponent<PhysicalBehaviour>().ContextMenuOptions.Buttons.Add(
                        new ContextMenuButton("ponyCurse", "Curse / Uncurse", "Better not",
                            new UnityAction[] { () => pony.Curse() }));
                }
            });
        }
    }

    public class Pony : MonoBehaviour
    {
        AudioSource voice;
        SpriteRenderer sprite;
        Rigidbody2D body;
        bool cursed;
        float nextStep, nextSound, nextSearch, nextTeleport;
        Transform victim;
        PersonBehaviour prey;
        readonly System.Collections.Generic.HashSet<PersonBehaviour> torn =
            new System.Collections.Generic.HashSet<PersonBehaviour>();

        public Sprite[] teleportFrames;
        public AudioSource teleportSound;
        public bool canTeleport;

        public void Init(AudioClip clip)
        {
            sprite = GetComponent<SpriteRenderer>();
            body = GetComponent<Rigidbody2D>();
            voice = gameObject.AddComponent<AudioSource>();
            voice.clip = clip;
            voice.spatialBlend = 0f;
            voice.volume = 1f;
            Global.main.AddAudioSource(voice);
        }

        Sprite[] aura;
        SpriteRenderer glow;
        float glowUntil;

        public void AddHorn(Sprite[] frames, Vector2 pixel)
        {
            aura = frames;
            Bounds size = sprite.sprite.bounds;
            glow = new GameObject("aura").AddComponent<SpriteRenderer>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(
                (pixel.x / sprite.sprite.rect.width - 0.5f) * size.size.x,
                (0.5f - pixel.y / sprite.sprite.rect.height) * size.size.y);
            glow.sortingLayerID = sprite.sortingLayerID;
            glow.sortingOrder = sprite.sortingOrder + 1;
            glow.enabled = false;
        }

        Sprite[] burst;
        SpriteRenderer flash;
        AudioSource magic;
        float burstStart = -10f;

        public void AddBurst(Sprite[] frames, Vector2 pixel, AudioClip clip)
        {
            burst = frames;
            flash = new GameObject("burst").AddComponent<SpriteRenderer>();
            flash.transform.SetParent(transform, false);
            Bounds size = sprite.sprite.bounds;
            flash.transform.localPosition = new Vector3(
                (pixel.x / sprite.sprite.rect.width - 0.5f) * size.size.x,
                (0.5f - pixel.y / sprite.sprite.rect.height) * size.size.y);
            flash.sortingLayerID = sprite.sortingLayerID;
            flash.sortingOrder = sprite.sortingOrder + 2;
            flash.enabled = false;

            magic = gameObject.AddComponent<AudioSource>();
            magic.clip = clip;
            magic.spatialBlend = 0f;
            Global.main.AddAudioSource(magic);
        }

        void LateUpdate()
        {
            if (flash != null)
            {
                int frame = (int)((Time.time - burstStart) / 0.08f);
                flash.enabled = frame >= 0 && frame < burst.Length;
                if (flash.enabled) flash.sprite = burst[frame];
            }

            if (glow == null) return;
            glow.enabled = Time.time < glowUntil;
            if (glow.enabled) glow.sprite = aura[(int)(Time.time * 12f) % aura.Length];
        }

        public void Curse()
        {
            cursed = !cursed;
            sprite.color = cursed ? new Color(0.55f, 0.2f, 0.2f) : Color.white;
            if (glow != null) glow.color = cursed ? new Color(1f, 0.15f, 0.15f) : Color.white;
            voice.pitch = cursed ? 0.45f : 1f;
            nextSound = Time.time + 3f;
            nextTeleport = Time.time + 3f;
        }
        public void Use(ActivationPropagation activation)
        {
            voice.Play();
            glowUntil = Time.time + Mathf.Max(2f, voice.clip.length);
            if (magic != null)
            {
                magic.Play();
                burstStart = Time.time;
            }
        }

        void Flash(Vector3 position)
        {
            if (teleportFrames == null) return;

            SpriteRenderer r = new GameObject("teleport").AddComponent<SpriteRenderer>();
            r.transform.position = position;
            r.sortingLayerID = sprite.sortingLayerID;
            r.sortingOrder = sprite.sortingOrder + 3;
            r.gameObject.AddComponent<OneShot>().frames = teleportFrames;
        }

        bool Teleport(Vector2 human)
        {
            Collider2D own = GetComponent<Collider2D>();
            Vector2 half = own.bounds.extents;
            float first = Random.value < 0.5f ? -1f : 1f;

            foreach (Vector2 option in new Vector2[] { new Vector2(first, 3.5f), new Vector2(-first, 3.5f),
                                                       new Vector2(first, 2.3f), new Vector2(-first, 2.3f) })
            {
                float side = option.x;
                Vector2 from = human + new Vector2(side * option.y, 1f);
                foreach (RaycastHit2D floor in Physics2D.RaycastAll(from, Vector2.down, 10f))
                {
                    if (floor.collider.isTrigger || floor.collider.transform.IsChildOf(transform)) continue;
                    if (floor.collider.GetComponentInParent<PersonBehaviour>() != null) continue;

                    Vector2 spot = new Vector2(from.x, floor.point.y + half.y + 0.1f);
                    bool free = true;
                    foreach (Collider2D other in Physics2D.OverlapBoxAll(spot, half * 1.8f, 0f))
                        if (!other.isTrigger && !other.transform.IsChildOf(transform)) free = false;
                    foreach (RaycastHit2D wall in Physics2D.LinecastAll(human, spot))
                        if (!wall.collider.isTrigger && !wall.collider.transform.IsChildOf(transform)
                            && wall.collider.GetComponentInParent<PersonBehaviour>() == null) free = false;
                    if (!free) break;

                    Flash(transform.position);
                    transform.position = new Vector3(spot.x, spot.y, transform.position.z);
                    Flash(transform.position);
                    glowUntil = Time.time + 0.5f;
                    teleportSound.Play();
                    transform.rotation = Quaternion.identity;
                    body.velocity = Vector2.zero;
                    body.angularVelocity = 0f;

                    Vector3 scale = transform.localScale;
                    scale.x = side * Mathf.Abs(scale.x);
                    transform.localScale = scale;
                    nextStep = Time.time + 1.5f;
                    return true;
                }
            }
            return false;
        }

        void Update()
        {
            if (!cursed) return;

            if (Time.time > nextSound)
            {
                voice.pitch = Random.Range(0.3f, 0.6f);
                voice.Play();
                nextSound = Time.time + Random.Range(6f, 15f);
            }

            if (Time.time > nextSearch)
            {
                nextSearch = Time.time + 0.3f;
                PersonBehaviour current = prey;
                victim = null;
                prey = null;
                float best = 25f;
                foreach (PersonBehaviour person in FindObjectsOfType<PersonBehaviour>())
                {
                    if (torn.Contains(person) || !person.IsAlive()) continue;
                    float d = Vector2.Distance(person.transform.GetChild(0).position, transform.position);
                    if (person == current) d -= 1f;
                    if (d < best) { best = d; victim = person.transform.GetChild(0); prey = person; }
                }
            }

            Vector2 mouse = Camera.main.ScreenToWorldPoint(Input.mousePosition);
            if (victim == null || Vector2.Distance(mouse, transform.position) < 5f) return;

            Vector2 legs = (Vector2)transform.position - new Vector2(0f, GetComponent<Collider2D>().bounds.extents.y * 0.6f);
            bool blocked = !Sight.Clear(transform, victim);
            foreach (RaycastHit2D hit in Physics2D.LinecastAll(legs, new Vector2(victim.position.x, legs.y)))
                if (!hit.collider.isTrigger && !hit.collider.transform.IsChildOf(transform)
                    && hit.collider.GetComponentInParent<PersonBehaviour>() == null) blocked = true;
            if (blocked) nextTeleport = Mathf.Min(nextTeleport, Time.time + 0.7f);

            if (canTeleport && Time.time > nextTeleport && (blocked || Vector2.Distance(victim.position, transform.position) > 5f))
            {
                nextTeleport = Time.time + Random.Range(3f, 6f);
                if (Teleport(victim.position)) return;
            }

            foreach (LimbBehaviour part in prey != null ? prey.Limbs : new LimbBehaviour[0])
            {
                if (part == null || GetComponent<Collider2D>().bounds.SqrDistance(part.transform.position) > 0.5f) continue;
                if (!Sight.Clear(transform, part.transform)) continue;

                torn.Add(prey);
                foreach (LimbBehaviour limb in prey.Limbs)
                {
                    if (limb == null) continue;
                    limb.Slice();
                    Rigidbody2D piece = limb.GetComponent<Rigidbody2D>();
                    if (piece != null) piece.velocity += Random.insideUnitCircle * 7f;
                }
                voice.pitch = 0.35f;
                voice.Play();
                victim = null;
                prey = null;
                nextSearch = Time.time + 2f;
                return;
            }

            if (Mathf.Abs(victim.position.x - transform.position.x) < 0.8f) return;

            if (Time.time > nextStep && Mathf.Abs(body.velocity.y) < 0.5f)
            {
                nextStep = Time.time + 0.7f;
                float side = Mathf.Sign(victim.position.x - transform.position.x);
                if (Mathf.Abs(victim.position.x - transform.position.x) > 1f)
                {
                    Vector3 scale = transform.localScale;
                    scale.x = -side * Mathf.Abs(scale.x);
                    transform.localScale = scale;
                }
                body.velocity = new Vector2(side * 2f, 4.5f);
                body.angularVelocity = Mathf.DeltaAngle(transform.eulerAngles.z, 0f) * 3f;
            }
        }
    }

    public class OneShot : MonoBehaviour
    {
        public Sprite[] frames;
        float time;

        void Update()
        {
            time += Time.deltaTime;
            int frame = (int)(time / 0.08f);
            if (frame >= frames.Length) Destroy(gameObject);
            else GetComponent<SpriteRenderer>().sprite = frames[frame];
        }
    }

    public static class Sight
    {
        public static bool Clear(Transform from, Transform to)
        {
            foreach (RaycastHit2D hit in Physics2D.LinecastAll(from.position, to.position))
            {
                if (hit.collider.isTrigger || hit.collider.transform.IsChildOf(from)) continue;
                if (hit.collider.GetComponentInParent<PersonBehaviour>() != null) continue;
                return false;
            }
            return true;
        }
    }
}
