/** The avatars an admin can pick, by role and by job. Keys match Avatars.Keys in the API; no key at all means the gym's logo. */
export interface AvatarChoice { key: string, label: string, from: string, to: string, ink: string }

export const avatarChoices: AvatarChoice[] = [
  { key: 'owner', label: 'Chủ phòng tập', from: '#7a5a26', to: '#2c1f0d', ink: '#ffe3a3' },
  { key: 'manager', label: 'Quản lý', from: '#35594a', to: '#14231c', ink: '#eadbb8' },
  { key: 'reception', label: 'Lễ tân, tư vấn', from: '#2f5a66', to: '#10222a', ink: '#cfe6ea' },
  { key: 'gym', label: 'HLV Gym', from: '#3d4a45', to: '#151b19', ink: '#f0d39a' },
  { key: 'pilates', label: 'HLV Pilates', from: '#7b4a57', to: '#2b161d', ink: '#f6d3d9' },
  { key: 'mat', label: 'Mat Pilates, thư giãn', from: '#5b4f78', to: '#1f1a2e', ink: '#e4d8f5' },
  { key: 'boxing', label: 'HLV Boxing', from: '#8a3b2c', to: '#30120c', ink: '#ffd2b8' },
  { key: 'cardio', label: 'Sức khỏe, cardio', from: '#2f6b56', to: '#0f261e', ink: '#c9f0da' },
  { key: 'content', label: 'Ảnh & nội dung', from: '#4d5a33', to: '#1a2010', ink: '#e8ecc0' },
  { key: 'marketing', label: 'Truyền thông', from: '#8a5a2a', to: '#2e1c0b', ink: '#ffdcae' },
  { key: 'dev', label: 'Kỹ thuật', from: '#33506e', to: '#111c2a', ink: '#cfe0f5' },
]
