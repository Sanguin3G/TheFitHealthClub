<script setup lang="ts">
import type { ClassType, Coach } from '~/types/site'

// Full profiles on the coaches page; `compact` is a one-line list for the home preview.
const props = defineProps<{ coaches: Coach[], classTypes?: ClassType[], compact?: boolean }>()
const { t } = useI18n()
const localized = useLocalized()
const localePath = useLocalePath()

// Vietnamese names: family name first, given name last → "Đỗ Xuân Cương" = "ĐC".
const initials = (name: string) => {
  const words = name.trim().split(/\s+/)
  return words.length > 1 ? `${words[0]![0]}${words.at(-1)![0]}` : (words[0]?.[0] ?? '')
}
const flags: Record<string, string> = { vi: 'flag:vn-4x3', en: 'flag:gb-4x3', zh: 'flag:cn-4x3' }
const classes = (c: Coach) => c.classTypeIds
  .map(id => props.classTypes?.find(ct => ct.id === id))
  .filter((ct): ct is ClassType => !!ct)
</script>

<template>
  <ul v-if="compact" class="coach-compact">
    <li v-for="c in coaches" :key="c.id">
      <span class="avatar" aria-hidden="true">
        <img v-if="c.photoUrl" :src="c.photoUrl" alt="">
        <template v-else>{{ initials(c.name) }}</template>
      </span>
      <span><strong>{{ c.name }}</strong><br><span class="muted">{{ localized(c.role) }}</span></span>
    </li>
  </ul>

  <div v-else>
    <article v-for="c in coaches" :key="c.id" class="coach">
      <div class="coach__photo">
        <img v-if="c.photoUrl" :src="c.photoUrl" :alt="c.name" width="320" height="400" loading="lazy">
        <span v-else class="coach__placeholder" aria-hidden="true">{{ initials(c.name) }}</span>
      </div>

      <div class="coach__body">
        <h2 class="coach__name">{{ c.name }}</h2>
        <p class="coach__role">{{ localized(c.role) }}</p>
        <p class="coach__bio">{{ localized(c.bio) }}</p>

        <dl class="facts">
          <template v-if="c.specialties.length">
            <dt><Icon name="ph:target-duotone" /> {{ t('coaches.specialties') }}</dt>
            <dd>{{ c.specialties.map(localized).join(' · ') }}</dd>
          </template>
          <template v-if="classes(c).length">
            <dt><Icon name="ph:calendar-dots-duotone" /> {{ t('coaches.teaches') }}</dt>
            <dd>{{ classes(c).map(ct => localized(ct.name)).join(' · ') }}</dd>
          </template>
          <template v-if="c.yearsExperience">
            <dt><Icon name="ph:medal-duotone" /> {{ t('coaches.experience') }}</dt>
            <dd>{{ t('coaches.years', { n: c.yearsExperience }) }}</dd>
          </template>
          <template v-if="c.certifications.length">
            <dt><Icon name="ph:certificate-duotone" /> {{ t('coaches.certifications') }}</dt>
            <dd>
              <ul class="certs"><li v-for="(cert, i) in c.certifications" :key="i">{{ localized(cert) }}</li></ul>
            </dd>
          </template>
          <template v-if="c.languages.length">
            <dt><Icon name="ph:translate-duotone" /> {{ t('coaches.languages') }}</dt>
            <dd class="langs">
              <span v-for="l in c.languages" :key="l"><Icon :name="flags[l] ?? 'ph:globe'" class="flag" /> {{ t(`coaches.lang.${l}`) }}</span>
            </dd>
          </template>
        </dl>

        <NuxtLink :to="localePath({ name: 'contact' })" class="coach__cta">
          {{ t('coaches.trainWith', { name: c.name.split(' ').at(-1) }) }} <Icon name="ph:arrow-right" />
        </NuxtLink>
      </div>
    </article>
  </div>
</template>

<style scoped>
.coach-compact { list-style: none; margin: 0; padding: 0; display: flex; flex-wrap: wrap; gap: 1rem 2rem; }
.coach-compact li { display: flex; align-items: center; gap: 0.75rem; font-size: 0.95rem; line-height: 1.35; }
.avatar {
  display: grid; place-items: center; width: 2.75rem; height: 2.75rem; border-radius: 50%; overflow: hidden;
  background: var(--brand); color: var(--on-brand); font-size: 0.85rem; box-shadow: 0 0 0 1px var(--accent);
}
.avatar img { width: 100%; height: 100%; object-fit: cover; }

.coach { display: grid; gap: 1.25rem; padding-block: 2rem; border-bottom: 1px solid var(--line); }
.coach:first-child { padding-top: 0; }
.coach:last-child { border-bottom: 0; }
.coach__photo { width: 100%; max-width: 18rem; aspect-ratio: 4 / 5; border-radius: 4px; overflow: hidden; background: var(--bg-alt); box-shadow: var(--shadow); }
.coach__photo img { width: 100%; height: 100%; object-fit: cover; }
.coach__placeholder {
  display: grid; place-items: center; height: 100%;
  font-family: var(--font-serif); font-style: italic; font-size: 3.5rem; color: var(--accent);
  background: radial-gradient(80% 60% at 50% 0, var(--glow), transparent 70%), var(--bg-alt);
}
.coach__name { font-size: clamp(1.4rem, 3vw, 1.9rem); }
.coach__role { color: var(--accent); font-size: 0.85rem; letter-spacing: 0.06em; text-transform: uppercase; margin-top: 0.35rem; }
.coach__bio { margin-top: 0.85rem; max-width: 60ch; }

.facts { display: grid; grid-template-columns: auto 1fr; gap: 0.5rem 1.25rem; margin: 1.25rem 0 0; font-size: 0.95rem; }
.facts dt { display: flex; align-items: center; gap: 0.4rem; color: var(--muted); white-space: nowrap; }
.facts dd { margin: 0; }
.certs { margin: 0; padding-left: 1.1rem; }
.langs { display: flex; flex-wrap: wrap; gap: 0.25rem 1rem; }
.langs span { display: inline-flex; align-items: center; gap: 0.35rem; }
.coach__cta { display: inline-flex; align-items: center; gap: 0.35rem; margin-top: 1.25rem; }

@media (max-width: 479px) {
  .facts { grid-template-columns: 1fr; gap: 0.15rem; }
  .facts dd { margin-bottom: 0.5rem; }
}
@media (min-width: 768px) {
  .coach { grid-template-columns: 18rem 1fr; gap: 2.5rem; align-items: start; }
}
</style>
