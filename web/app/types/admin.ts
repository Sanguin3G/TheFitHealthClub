// Shapes the admin API returns and accepts (the API's entity JSON, camelCase).
import type { ContactChannel, Day, LocalizedText, MediaCategory, OpeningHours, ReviewSource } from './site'

interface Editable { id: number, sortOrder: number, isVisible: boolean, needsConfirmation: boolean }

export interface AdminSettings {
  id: number
  brandName: string
  tagline: LocalizedText
  ctaText: LocalizedText | null
  contacts: ContactChannel[]
  address: LocalizedText
  latitude: number
  longitude: number
  googleMapsUrl: string
  mapEmbedUrl: string | null
  openingHours: OpeningHours[]
  announcementEnabled: boolean
  announcement: LocalizedText
  announcementFrom: string | null
  announcementUntil: string | null
  logoUrl: string | null
  heroImageUrl: string | null
  shareImageUrl: string | null
  googleRating: number | null
  googleReviewCount: number | null
  googleRatingUpdatedOn: string | null
  pricingNote: LocalizedText | null
  ownerReviewerNames: string[]
  needsConfirmation: boolean
}

export interface AdminCoach extends Editable {
  name: string, role: LocalizedText, bio: LocalizedText, photoUrl: string | null
  specialties: LocalizedText[], certifications: LocalizedText[], yearsExperience: number | null, languages: string[]
}

export interface AdminService extends Editable {
  name: LocalizedText, description: LocalizedText, icon: string
  audience: LocalizedText | null, includes: LocalizedText[], firstSession: LocalizedText | null
  format: LocalizedText | null, withCoach: boolean, intensity: number | null
}

export interface AdminGoal extends Editable { name: LocalizedText, icon: string, advice: LocalizedText | null, serviceIds: number[] }

export interface AdminFaq extends Editable { question: LocalizedText, answer: LocalizedText }

export interface AdminPlan extends Editable {
  serviceId: number, name: LocalizedText, sessions: number | null, validityDays: number | null
  priceVnd: number | null, promoPriceVnd: number | null, promoUntil: string | null
  isHighlighted: boolean, note: LocalizedText | null
}

export interface AdminClassType extends Editable {
  name: LocalizedText, description: LocalizedText, defaultCapacity: number, defaultDurationMinutes: number, color: string
}

export interface AdminSlot extends Editable {
  classTypeId: number, coachId: number | null, day: Day, startTime: string
  durationMinutes: number, capacity: number, validFrom: string | null, validUntil: string | null
}

export interface AdminException {
  id: number, classSlotId: number, date: string, kind: 'Cancelled' | 'Changed'
  newStartTime: string | null, newCoachId: number | null, note: LocalizedText | null
}

export interface AdminSpecialHours {
  id: number, date: string, isClosed: boolean, opens: string | null, closes: string | null, note: LocalizedText
}

export interface AdminReview extends Editable {
  authorName: string, source: ReviewSource, externalId: string | null, rating: number
  text: string, language: string, sourceUrl: string | null, reviewedOn: string | null
  photoUrls: string[], contactEmail: string | null, contactPhone: string | null, shortName: boolean
}

export type RequestStatus = 'New' | 'Contacted' | 'Joined' | 'Closed'
export interface AdminRequest {
  id: number, name: string, phone: string, message: string | null, preferredContact: 'phone' | 'zalo'
  topic: string | null, language: string, status: RequestStatus, adminNote: string | null, createdAt: string
}

export type ReportStatus = 'New' | 'Fixed' | 'Ignored'
export interface AdminProblemReport {
  id: number, description: string, pageUrl: string | null, contact: string | null, errorCode: string | null
  userAgent: string | null, source: 'website' | 'admin', screenshotUrls: string[], status: ReportStatus
  adminNote: string | null, createdAt: string
}

export type AlertLevel = 'Info' | 'Warning' | 'Critical'
export interface AdminAlert {
  id: number, firstAt: string, lastAt: string, level: AlertLevel, kind: string
  title: string, advice: string | null, technical: string | null, count: number, isRead: boolean
}

export interface ChangeEntry { id: number, at: string, area: string, action: string, title: string }

export interface AdminMedia extends Editable {
  url: string, alt: LocalizedText, category: MediaCategory, width: number, height: number, credit: string | null
}

export interface StoredImage { url: string, width: number, height: number }


export const emptyText = (): LocalizedText => ({ vi: '', en: '', zh: '' })
