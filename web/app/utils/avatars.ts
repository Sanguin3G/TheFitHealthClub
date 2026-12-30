import type { AdminRole } from '~/types/admin'

/** The avatars an admin can pick, each in its own colour. Keys and roles match Avatars in the API; no key at all means the gym's logo. */
export interface AvatarChoice { key: string, label: string, light: string, dark: string, /** Only for people with this role. */ role?: AdminRole }

export const avatarChoices: AvatarChoice[] = [
  { key: 'owner', label: 'Chủ phòng tập', light: '#a8792f', dark: '#4a300d', role: 'Owner' },
  { key: 'dev', label: 'Người phát triển', light: '#3f6ea3', dark: '#14283f', role: 'Developer' },
  { key: 'content', label: 'Quản lý nội dung', light: '#7a5aa6', dark: '#2a1b42', role: 'Staff' },
  { key: 'manager', label: 'Quản lý', light: '#2f7d62', dark: '#0f3126' },
  { key: 'gym', label: 'HLV Gym', light: '#5b6660', dark: '#1c2320' },
  { key: 'pilates', label: 'HLV Pilates', light: '#b8637a', dark: '#4a1c2a' },
  { key: 'boxing', label: 'HLV Boxing', light: '#b9402f', dark: '#4a120b' },
]
