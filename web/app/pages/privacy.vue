<script setup lang="ts">
definePageMeta({ i18n: { paths: { vi: '/chinh-sach-bao-mat', en: '/privacy', zh: '/privacy' } } })

const { t } = useI18n()
const localized = useLocalized()
const { data: site } = await useSite()
const links = useContactLinks(site)

useSeoMeta({
  title: () => t('privacy.title'),
  description: () => t('privacy.lead'),
})

const summaryItems = [
  { key: 'noSpam', icon: 'ph:phone-slash-duotone' },
  { key: 'masked', icon: 'ph:eye-slash-duotone' },
  { key: 'exif', icon: 'ph:lock-key-duotone' },
  { key: 'fastDelete', icon: 'ph:clock-countdown-duotone' },
] as const

const rightItems = [
  { key: 'know', icon: 'ph:info-duotone' },
  { key: 'consent', icon: 'ph:check-circle-duotone' },
  { key: 'edit', icon: 'ph:pencil-simple-duotone' },
  { key: 'delete', icon: 'ph:trash-duotone' },
  { key: 'restrict', icon: 'ph:hand-palm-duotone' },
  { key: 'complain', icon: 'ph:gavel-duotone' },
] as const
</script>

<template>
  <div v-if="site">
    <header class="intro">
      <div class="wrap">
        <p class="section__label"><Icon name="ph:shield-check-duotone" /> {{ t('privacy.eyebrow') }}</p>
        <h1 class="intro__title">{{ t('privacy.title') }}</h1>
        <p class="intro__lead muted">{{ t('privacy.lead') }}</p>
      </div>
    </header>

    <section class="page-body">
      <div class="wrap doc">
        <!-- At-a-glance commitments -->
        <aside class="board summary">
          <p class="group__title"><Icon name="ph:sparkle-duotone" /> {{ t('privacy.summaryTitle') }}</p>
          <ul class="summary__grid">
            <li v-for="item in summaryItems" :key="item.key" class="summary__item">
              <span class="summary__ico" aria-hidden="true"><Icon :name="item.icon" /></span>
              <div>
                <strong>{{ t(`privacy.summary.${item.key}.title`) }}</strong>
                <p class="muted">{{ t(`privacy.summary.${item.key}.body`) }}</p>
              </div>
            </li>
          </ul>
        </aside>

        <section class="doc__sec">
          <h2><Icon name="ph:database-duotone" /> {{ t('privacy.collectedTitle') }}</h2>
          <p class="muted">{{ t('privacy.collectedIntro') }}</p>
          <table class="doc__table">
            <thead>
              <tr>
                <th scope="col">{{ t('privacy.colForm') }}</th>
                <th scope="col">{{ t('privacy.colData') }}</th>
                <th scope="col">{{ t('privacy.colPurpose') }}</th>
              </tr>
            </thead>
            <tbody>
              <tr>
                <th scope="row" :data-label="t('privacy.colForm')">
                  <span class="feat"><Icon name="ph:calendar-check-duotone" /> {{ t('privacy.rows.contactForm') }}</span>
                </th>
                <td :data-label="t('privacy.colData')">{{ t('privacy.rows.contactData') }}</td>
                <td :data-label="t('privacy.colPurpose')">{{ t('privacy.rows.contactPurpose') }}</td>
              </tr>
              <tr>
                <th scope="row" :data-label="t('privacy.colForm')">
                  <span class="feat"><Icon name="ph:star-duotone" /> {{ t('privacy.rows.reviewForm') }}</span>
                </th>
                <td :data-label="t('privacy.colData')">{{ t('privacy.rows.reviewData') }}</td>
                <td :data-label="t('privacy.colPurpose')">{{ t('privacy.rows.reviewPurpose') }}</td>
              </tr>
              <tr>
                <th scope="row" :data-label="t('privacy.colForm')">
                  <span class="feat"><Icon name="ph:bug-duotone" /> {{ t('privacy.rows.reportForm') }}</span>
                </th>
                <td :data-label="t('privacy.colData')">{{ t('privacy.rows.reportData') }}</td>
                <td :data-label="t('privacy.colPurpose')">{{ t('privacy.rows.reportPurpose') }}</td>
              </tr>
              <tr>
                <th scope="row" :data-label="t('privacy.colForm')">
                  <span class="feat"><Icon name="ph:shield-warning-duotone" /> {{ t('privacy.rows.spamTitle') }}</span>
                </th>
                <td :data-label="t('privacy.colData')">{{ t('privacy.rows.spamData') }}</td>
                <td :data-label="t('privacy.colPurpose')">{{ t('privacy.rows.spamPurpose') }}</td>
              </tr>
              <tr>
                <th scope="row" :data-label="t('privacy.colForm')">
                  <span class="feat"><Icon name="ph:chart-bar-duotone" /> {{ t('privacy.rows.statsTitle') }}</span>
                </th>
                <td :data-label="t('privacy.colData')">{{ t('privacy.rows.statsData') }}</td>
                <td :data-label="t('privacy.colPurpose')">{{ t('privacy.rows.statsPurpose') }}</td>
              </tr>
            </tbody>
          </table>
        </section>

        <section class="doc__sec">
          <h2><Icon name="ph:shield-check-duotone" /> {{ t('privacy.securityTitle') }}</h2>
          <p>{{ t('privacy.securityBody') }}</p>
        </section>

        <section class="doc__sec">
          <h2><Icon name="ph:scales-duotone" /> {{ t('privacy.rightsTitle') }}</h2>
          <p class="muted">{{ t('privacy.rightsIntro') }}</p>
          <ul class="rights">
            <li v-for="r in rightItems" :key="r.key" class="rights__item">
              <span class="rights__ico" aria-hidden="true"><Icon :name="r.icon" /></span>
              <div>
                <strong>{{ t(`privacy.rights.${r.key}.title`) }}</strong>
                <p class="muted">{{ t(`privacy.rights.${r.key}.body`) }}</p>
              </div>
            </li>
          </ul>
        </section>

        <section class="doc__sec">
          <h2><Icon name="ph:buildings-duotone" /> {{ t('privacy.controllerTitle') }}</h2>
          <div class="board">
            <dl class="kv">
              <div class="kv__row">
                <dt><Icon name="ph:barbell-duotone" /> {{ t('privacy.controllerLabel') }}</dt>
                <dd class="kv__brand">
                  <strong>{{ site.brandName }}</strong>
                  <span class="kv__badge muted">{{ t('privacy.updated') }}</span>
                </dd>
              </div>
              <div class="kv__row">
                <dt><Icon name="ph:map-pin-duotone" /> {{ t('visit.address') }}</dt>
                <dd>{{ localized(site.address) }}</dd>
              </div>
              <div v-if="links" class="kv__row">
                <dt><Icon name="ph:phone-duotone" /> {{ t('visit.reach') }}</dt>
                <dd>
                  <a :href="links.call">{{ site.phone }}</a>
                  <template v-if="site.email"> · <a :href="`mailto:${site.email}`">{{ site.email }}</a></template>
                </dd>
              </div>
            </dl>
          </div>
        </section>
      </div>
    </section>
  </div>
</template>

<style scoped>
.intro {
  padding-block: clamp(2.5rem, 7vw, 4.5rem) 1.5rem;
  background: radial-gradient(90% 120% at 50% -40%, var(--glow), transparent 60%);
}
.intro__title { font-size: clamp(2rem, 5.5vw, 3.1rem); letter-spacing: -0.01em; }
.intro__lead { margin-top: 0.75rem; max-width: 62ch; font-size: 1.05rem; }

.doc { display: grid; gap: 2rem; max-width: 56rem; min-width: 0; }
.doc__sec { display: grid; gap: 0.8rem; padding-top: 1.75rem; border-top: 1px solid var(--line); min-width: 0; }
.doc__sec h2 { display: flex; align-items: center; gap: 0.5rem; font-size: 1.25rem; }
.doc__sec > p { max-width: 68ch; }

/* At-a-glance summary strip */
.summary { padding-bottom: 1.15rem; }
.summary__grid {
  list-style: none; margin: 0.5rem 0 0; padding: 0;
  display: grid; gap: 0.85rem 1.5rem;
}
.summary__item { display: flex; align-items: flex-start; gap: 0.7rem; min-width: 0; }
.summary__ico {
  flex-shrink: 0; width: 2rem; height: 2rem; border-radius: 6px;
  display: grid; place-items: center; font-size: 1.1rem;
  background: color-mix(in srgb, var(--accent) 13%, var(--bg));
  border: 1px solid color-mix(in srgb, var(--accent) 30%, var(--line));
  color: var(--accent);
}
.summary__item strong { display: block; font-size: 0.95rem; line-height: 1.3; margin-bottom: 0.15rem; }
.summary__item p { font-size: 0.88rem; line-height: 1.5; }
@media (min-width: 640px) { .summary__grid { grid-template-columns: repeat(2, minmax(0, 1fr)); } }

/* Data table */
.doc__table { width: 100%; border-collapse: collapse; font-size: 0.93rem; border: 1px solid var(--line); background: var(--surface); }
.doc__table th, .doc__table td { padding: 0.75rem 0.9rem; text-align: left; border-bottom: 1px solid var(--line); vertical-align: top; overflow-wrap: break-word; }
.doc__table thead th { font-size: 0.74rem; letter-spacing: 0.08em; text-transform: uppercase; color: var(--muted); background: var(--bg-alt); }
.doc__table tbody tr:last-child > * { border-bottom: 0; }
.doc__table tbody th { font-weight: 600; white-space: nowrap; }
.feat { display: inline-flex; align-items: center; gap: 0.45rem; }
.feat :deep(.iconify) { font-size: 1.1rem; color: var(--accent); }

@media (max-width: 639px) {
  .doc__table thead { display: none; }
  .doc__table, .doc__table tbody, .doc__table tr, .doc__table th, .doc__table td { display: block; width: 100%; }
  .doc__table tr { padding: 0.8rem 0.9rem; border-bottom: 1px solid var(--line); }
  .doc__table tr:last-child { border-bottom: 0; }
  .doc__table tbody th { border: 0; padding: 0 0 0.35rem; white-space: normal; font-size: 0.98rem; }
  .doc__table td { border: 0; padding: 0.25rem 0; white-space: normal; overflow-wrap: anywhere; font-size: 0.9rem; }
  .doc__table td::before {
    content: attr(data-label); display: block;
    font-size: 0.72rem; letter-spacing: 0.06em; text-transform: uppercase;
    color: var(--muted); font-weight: 600; margin-bottom: 0.08rem;
  }
}

/* 6 Data Subject Rights */
.rights {
  list-style: none; margin: 0.15rem 0 0; padding: 0;
  display: grid; gap: 0.75rem 1.5rem;
}
.rights__item {
  display: flex; align-items: flex-start; gap: 0.7rem;
  padding: 0.75rem 0.85rem;
  background: var(--surface); border: 1px solid var(--line); border-radius: 6px;
}
.rights__ico {
  flex-shrink: 0; width: 1.85rem; height: 1.85rem; border-radius: 50%;
  display: grid; place-items: center; font-size: 1rem;
  background: color-mix(in srgb, var(--accent) 12%, var(--bg));
  color: var(--accent);
}
.rights__item strong { display: block; font-size: 0.94rem; margin-bottom: 0.12rem; }
.rights__item p { font-size: 0.87rem; line-height: 1.5; }
@media (min-width: 640px) { .rights { grid-template-columns: repeat(2, minmax(0, 1fr)); } }

/* Controller key-value list (clean desktop row, stacked cleanly on mobile) */
.kv { margin: 0; padding-bottom: 0.25rem; }
.kv__row {
  display: grid; gap: 0.25rem 1.25rem;
  padding-block: 0.7rem; border-bottom: 1px solid var(--line);
  align-items: baseline;
}
.kv__row:last-child { border-bottom: 0; }
.kv__row dt {
  display: inline-flex; align-items: center; gap: 0.45rem;
  font-size: 0.86rem; font-weight: 600; color: var(--muted);
}
.kv__row dd { margin: 0; min-width: 0; overflow-wrap: break-word; }
.kv__brand { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 0.25rem 0.75rem; }
.kv__badge { font-size: 0.82rem; font-variant-numeric: tabular-nums; }
@media (min-width: 640px) {
  .kv__row { grid-template-columns: 12.5rem minmax(0, 1fr); }
  .kv__row dt { white-space: nowrap; }
}
</style>
