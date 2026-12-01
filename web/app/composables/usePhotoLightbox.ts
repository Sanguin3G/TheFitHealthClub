import type PhotoSwipeLightbox from 'photoswipe/lightbox'

/**
 * Full-screen photo viewer (PhotoSwipe) for every `a[data-pswp-width]` inside `root`.
 * Swipe and pinch-zoom on phones, arrow keys on desktop; closes on the X, Esc, or a click on the backdrop.
 * The viewer code is only downloaded when a photo is first opened.
 */
export function usePhotoLightbox(root: Ref<HTMLElement | undefined>) {
  const { t } = useI18n()
  let lightbox: PhotoSwipeLightbox | null = null

  onMounted(async () => {
    if (!root.value) return
    const { default: Lightbox } = await import('photoswipe/lightbox')
    await import('photoswipe/style.css')
    await import('~/assets/css/lightbox.css')

    lightbox = new Lightbox({
      gallery: root.value,
      children: 'a[data-pswp-width]',
      pswpModule: () => import('photoswipe'),
      bgOpacity: 0.92,
      bgClickAction: 'close',
      imageClickAction: 'zoom-or-close',
      tapAction: 'toggle-controls',
      showHideAnimationType: 'zoom',
      paddingFn: viewport => (viewport.x < 700 ? { top: 56, bottom: 72, left: 0, right: 0 } : { top: 64, bottom: 88, left: 72, right: 72 }),
      closeTitle: t('lightbox.close'),
      zoomTitle: t('lightbox.zoom'),
      arrowPrevTitle: t('lightbox.prev'),
      arrowNextTitle: t('lightbox.next'),
      errorMsg: t('lightbox.error'),
    })

    // Caption under the photo, taken from the thumbnail's alt text.
    lightbox.on('uiRegister', () => {
      lightbox?.pswp?.ui?.registerElement({
        name: 'caption',
        order: 9,
        isButton: false,
        appendTo: 'root',
        onInit: (el, pswp) => {
          pswp.on('change', () => {
            el.textContent = pswp.currSlide?.data.element?.querySelector('img')?.getAttribute('alt') ?? ''
          })
        },
      })
    })

    lightbox.init()
  })

  onBeforeUnmount(() => {
    lightbox?.destroy()
    lightbox = null
  })
}
