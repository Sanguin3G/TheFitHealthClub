// Mirrors the API's SiteDto (api/TheFit.Api/Features/Public/PublicEndpoints.cs).
export interface LocalizedText { vi: string, en?: string | null, zh?: string | null }

export type Day = 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday' | 'Sunday'
export type PriceCategory = 'Gym' | 'PersonalTraining' | 'Pilates' | 'Stretching'
export type ReviewSource = 'Google' | 'Facebook' | 'Zalo' | 'Website' | 'InPerson'

export interface OpeningHours { day: Day, opens: string | null, closes: string | null }

export interface SocialLinks {
  facebookUrl: string | null
  messengerUrl: string | null
  tikTokUrl: string | null
  instagramUrl: string | null
  weChatId: string | null
}

export interface Coach { id: number, name: string, role: LocalizedText, bio: LocalizedText, photoUrl: string | null }
export interface Price { id: number, category: PriceCategory, name: LocalizedText, priceVnd: number | null, note: LocalizedText | null }
export interface Session {
  id: number, day: Day, startTime: string, durationMinutes: number
  name: LocalizedText, capacity: number, coachName: string | null
}
export interface Review {
  id: number, authorName: string, source: ReviewSource, rating: number
  text: string, language: string, sourceUrl: string | null, reviewedOn: string | null
}

export type MediaCategory = 'Gym' | 'Pilates' | 'Space' | 'Team' | 'Promo'
export interface Media { id: number, url: string, alt: LocalizedText, category: MediaCategory, width: number, height: number }

export interface Site {
  brandName: string
  tagline: LocalizedText
  phone: string
  zaloPhone: string
  email: string | null
  address: LocalizedText
  latitude: number
  longitude: number
  googleMapsUrl: string
  openingHours: OpeningHours[]
  socials: SocialLinks
  announcement: LocalizedText | null
  googleRating: number | null
  googleReviewCount: number | null
  logoUrl: string | null
  heroImageUrl: string | null
  shareImageUrl: string | null
  coaches: Coach[]
  prices: Price[]
  schedule: Session[]
  reviews: Review[]
  gallery: Media[]
}
