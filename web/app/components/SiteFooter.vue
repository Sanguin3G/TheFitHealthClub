<script setup lang="ts">
const { t } = useI18n()
const localePath = useLocalePath()
const { data: site } = useSite()
const localized = useLocalized()
const links = useContactLinks(site)
const nav = useNav()
const report = useReport()
</script>

<template>
  <footer v-if="site && links" class="footer">
    <div class="wrap footer__grid">
      <div>
        <p class="footer__brand">{{ site.brandName }}</p>
        <p class="muted">{{ localized(site.address) }}</p>
        <p><a :href="links.call"><Icon name="ph:phone-duotone" /> {{ site.phone }}</a></p>
      </div>
      <ul class="footer__list">
        <li v-for="item in nav" :key="item.name">
          <NuxtLink :to="item.to"><Icon :name="item.icon" /> {{ item.label }}</NuxtLink>
        </li>
      </ul>
      <ul class="footer__list">
        <li><a :href="links.zalo" target="_blank" rel="noopener"><Icon name="simple-icons:zalo" size="1.5em" /> {{ t('contact.zalo') }}</a></li>
        <li v-if="links.facebook"><a :href="links.facebook" target="_blank" rel="noopener"><Icon name="simple-icons:facebook" /> {{ t('contact.facebook') }}</a></li>
        <li v-if="links.messenger"><a :href="links.messenger" target="_blank" rel="noopener"><Icon name="simple-icons:messenger" /> {{ t('contact.messenger') }}</a></li>
        <li v-if="links.tiktok"><a :href="links.tiktok" target="_blank" rel="noopener"><Icon name="simple-icons:tiktok" /> {{ t('contact.tiktok') }}</a></li>
      </ul>
    </div>
    <p class="wrap muted footer__copy">
      © {{ new Date().getFullYear() }} {{ site.brandName }}
      · <NuxtLink :to="localePath({ name: 'privacy' })" class="footer__link"><Icon name="ph:shield-check-duotone" /> {{ t('privacy.link') }}</NuxtLink>
      · <button type="button" class="footer__report" @click="report.open()"><Icon name="ph:bug-beetle-duotone" /> {{ t('report.link') }}</button>
    </p>
  </footer>
</template>

<style scoped>
.footer { border-top: 1px solid var(--line); background: var(--bg-alt); padding-block: 2.5rem 5rem; font-size: 0.9rem; }
.footer__grid { display: grid; gap: 1.75rem; }
.footer__brand { font-weight: 600; margin-bottom: 0.25rem; }
.footer__list { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.5rem; align-content: start; }
.footer__list a { display: inline-flex; align-items: center; gap: 0.4rem; text-decoration: none; }
.footer__list a:hover { text-decoration: underline; text-decoration-color: var(--accent); }
.footer__copy { margin-top: 2rem; font-size: 0.8rem; display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem 0.6rem; }
.footer__link { text-decoration-color: var(--line); display: inline-flex; align-items: center; gap: 0.25rem; }
.footer__link:hover { text-decoration-color: var(--accent); }
.footer__report { font: inherit; color: inherit; background: none; border: 0; padding: 0; cursor: pointer; text-decoration: underline; text-decoration-color: var(--line); display: inline-flex; align-items: center; gap: 0.25rem; }
.footer__report:hover { text-decoration-color: var(--accent); }
@media (min-width: 768px) {
  .footer { padding-bottom: 2.5rem; }
  .footer__grid { grid-template-columns: 2fr 1fr 1fr; }
}
</style>
