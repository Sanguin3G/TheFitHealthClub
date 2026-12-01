import { definePreset } from '@primeuix/themes'
import Aura from '@primeuix/themes/aura'

// Admin UI theme: PrimeVue's Aura, recoloured with The Fit's forest green.
export default {
  preset: definePreset(Aura, {
    semantic: {
      primary: {
        50: '#eef5f1', 100: '#d5e8de', 200: '#acd1bd', 300: '#7fb59a', 400: '#55977a',
        500: '#3a7a5f', 600: '#2d634d', 700: '#26503f', 800: '#203f33', 900: '#1a332a', 950: '#0e1d17',
      },
    },
  }),
  options: { darkModeSelector: '.dark', cssLayer: false },
}
