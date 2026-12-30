// Mirrors the API DTOs (api/TheFit.Api/Features/Public/PublicEndpoints.cs).
export interface LocalizedText { vi: string, en?: string | null, zh?: string | null }

export type Day = 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday'
export type ReviewSource = 'Google' | 'Facebook' | 'Zalo' | 'Website' | 'InPerson'
export type MediaCategory = 'Gym' | 'Pilates' | 'Space' | 'Team' | 'Promo' | 'Moments'
export type OccurrenceStatus = 'Scheduled' | 'Changed' | 'Cancelled'

export interface OpeningHours { day: Day, opens: string | null, closes: string | null }
export interface SpecialHours { date: string, isClosed: boolean, opens: string | null, closes: string | null, note: LocalizedText | null }

export type ContactKind = 'Phone' | 'Zalo' | 'Email' | 'Messenger' | 'WeChat' | 'WhatsApp' | 'Facebook' | 'TikTok' | 'Instagram' | 'Website'
export interface ContactChannel { kind: ContactKind, value: string, label: LocalizedText | null, isPrimary: boolean }

export interface SocialLinks {
  facebookUrl: string | null
  messengerUrl: string | null
  tikTokUrl: string | null
  instagramUrl: string | null
  weChatId: string | null
}

export interface Coach {
  id: number, name: string, role: LocalizedText, bio: LocalizedText, photoUrl: string | null
  specialties: LocalizedText[], certifications: LocalizedText[], yearsExperience: number | null
  languages: string[], classTypeIds: number[]
}

export interface Plan {
  id: number, name: LocalizedText, sessions: number | null, validityDays: number | null
  priceVnd: number | null, regularPriceVnd: number | null, promoUntil: string | null
  perSessionVnd: number | null, perMonthVnd: number | null, isHighlighted: boolean, note: LocalizedText | null
}
export interface Service {
  id: number, name: LocalizedText, description: LocalizedText, icon: string
  audience: LocalizedText | null, includes: LocalizedText[], firstSession: LocalizedText | null
  format: LocalizedText | null, withCoach: boolean, intensity: number | null, forForeignVisitors: boolean
  plans: Plan[]
}
export interface Goal { id: number, name: LocalizedText, icon: string, advice: LocalizedText | null, serviceIds: number[] }
export interface Faq { id: number, question: LocalizedText, answer: LocalizedText }

export interface ClassType { id: number, name: LocalizedText, description: LocalizedText, defaultCapacity: number, defaultDurationMinutes: number, color: string }

export interface Occurrence {
  slotId: number, date: string, start: string, end: string, classTypeId: number, coachId: number | null
  capacity: number, status: OccurrenceStatus, note: LocalizedText | null
}
export interface ScheduleWeek { from: string, days: number, classes: Occurrence[], closures: SpecialHours[] }

export interface Review {
  id: number, authorName: string, source: ReviewSource, rating: number
  text: string, language: string, sourceUrl: string | null, reviewedOn: string | null
  photoUrls: string[]
}

export type HeroFocus = 'left' | 'center' | 'right'
/** One homepage cover photo; focus = which side of the photo to keep when the screen crops it. */
export interface HeroSlide { url: string, focus: HeroFocus }

export interface Media { id: number, url: string, alt: LocalizedText, category: MediaCategory, width: number, height: number }

export type SocialPlatform = 'Facebook' | 'TikTok' | 'Instagram' | 'YouTube' | 'Other'
export type SocialCategory = 'Info' | 'Transformation' | 'ShortVideo' | 'Studio'
export interface SocialPost {
  id: number
  platform: SocialPlatform
  category: SocialCategory
  title: LocalizedText
  summary: LocalizedText | null
  url: string
  thumbnailUrl: string | null
  publishedOn: string | null
  isPinned: boolean
  isEvent: boolean
  eventDate: string | null
  eventEndDate: string | null
}

export type SeasonKey = 'tet' | 'women83' | 'women2010' | 'men1911' | 'summer' | 'winter' | 'noel' | 'newyear' | 'hungvuong' | 'april30' | 'quockhanh'

/** The owner's changes to one seasonal look; null means "use the default" (utils/season.ts). */
export interface SeasonLook {
  key: SeasonKey
  enabled: boolean
  showGreeting: boolean
  falling: boolean
  /** Small piece on the logo and the season's colour on links. */
  accents: boolean
  from: string | null
  until: string | null
  daysBefore: number | null
  daysAfter: number | null
  title: LocalizedText | null
  wish: LocalizedText | null
}

export interface Site {
  brandName: string
  tagline: LocalizedText
  ctaText: LocalizedText | null
  pageTitle: LocalizedText | null
  phone: string
  zaloPhone: string
  email: string | null
  address: LocalizedText
  latitude: number
  longitude: number
  googleMapsUrl: string
  mapEmbedUrl: string
  openingHours: OpeningHours[]
  specialHours: SpecialHours[]
  socials: SocialLinks
  contacts: ContactChannel[]
  announcement: LocalizedText | null
  seasons?: SeasonLook[]
  googleRating: number | null
  googleReviewCount: number | null
  googleRatingUpdatedOn: string | null
  pricingNote: LocalizedText | null
  foundedYear: number | null
  aboutStory: LocalizedText | null
  aboutPhilosophy: LocalizedText | null
  facilitiesNote: LocalizedText | null
  logoUrl: string | null
  heroSlides: HeroSlide[]
  heroSlideSeconds: number
  shareImageUrl: string | null
  coaches: Coach[]
  services: Service[]
  goals: Goal[]
  faqs: Faq[]
  classTypes: ClassType[]
  reviews: Review[]
  gallery: Media[]
  socialPosts: SocialPost[]
}
