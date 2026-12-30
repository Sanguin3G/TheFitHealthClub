// Shapes the admin API returns and accepts (the API's entity JSON, camelCase).
import type { ContactChannel, Day, HeroSlide, LocalizedText, MediaCategory, OpeningHours, ReviewSource, SeasonLook, SocialCategory, SocialPlatform } from './site'

interface Editable { id: number, sortOrder: number, isVisible: boolean, needsConfirmation: boolean }

export interface AdminSettings {
  id: number
  brandName: string
  tagline: LocalizedText
  ctaText: LocalizedText | null
  pageTitle: LocalizedText | null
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
  seasons: SeasonLook[]
  logoUrl: string | null
  heroSlides: HeroSlide[]
  heroSlideSeconds: number
  shareImageUrl: string | null
  googleRating: number | null
  googleReviewCount: number | null
  googleRatingUpdatedOn: string | null
  pricingNote: LocalizedText | null
  foundedYear: number | null
  aboutStory: LocalizedText | null
  aboutPhilosophy: LocalizedText | null
  facilitiesNote: LocalizedText | null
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
  format: LocalizedText | null, withCoach: boolean, intensity: number | null, forForeignVisitors: boolean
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
export type PreferredTime = 'any' | 'morning' | 'afternoon' | 'evening'
export type TrialDiscipline = 'gym-1-1' | 'pilates-1-1'
export interface AdminRequest {
  id: number, name: string, phone: string, address: string | null, discipline: TrialDiscipline | null
  message: string | null, preferredContact: 'phone' | 'zalo', preferredTime: PreferredTime | null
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

export interface AdminSocialPost extends Editable {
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

export interface AdminReportSettings {
  id: number
  recipients: string[]
  weeklyEnabled: boolean
  weeklyDay: Day
  monthlyEnabled: boolean
  monthlyDay: number
  sendHour: number
  includeVisits: boolean
  includeEnquiries: boolean
  includeReviews: boolean
  includeSchedule: boolean
  includeAlertsAndReports: boolean
  includeContentChecklist: boolean
  attachSpreadsheet: boolean
  lastWeeklySentOn: string | null
  lastMonthlySentOn: string | null
}

export interface AdminReportPreview {
  period: string
  periodLabel: string
  from: string
  to: string
  pageViews: number
  previousPageViews: number
  contactClicks: number
  topPages: { name: string, count: number }[]
  clicksByChannel: { name: string, count: number }[]
  totalEnquiries: number
  previousEnquiries: number
  newEnquiries: number
  contactedEnquiries: number
  joinedEnquiries: number
  closedEnquiries: number
  enquiriesByLanguage: Record<string, number>
  topTopics: { name: string, count: number }[]
  totalReviewsInPeriod: number
  averageReviewRating: number | null
  pendingReviews: number
  googleRating: number | null
  googleReviewCount: number | null
  activeWeeklySlots: number
  upcomingChanges: number
  upcomingClosures: number
  spamBlockedInPeriod: number
  openProblemReports: number
  unreadCriticalAlerts: number
  contentCompletionPercent: number
  unconfirmedItems: number
  totalContentItems: number
  mailConfigured: boolean
}

export type EnquiryEmailMode = 'Immediate' | 'DailyDigest' | 'Off'

export interface AdminEmailSettings {
  /** 'resend' | 'smtp' | null when sending isn't set up on the server. */
  provider: string | null
  senderAddress: string
  senderName: string | null
  defaultSenderName: string | null
  notifyEmails: string[]
  alertEmails: string[]
  /** Where mail to the site address is forwarded; empty = kept in Inbox → Email only. */
  forwardEmails: string[]
  /** Full addresses or "@domain". */
  blockedSenders: string[]
  inboundDailyLimit: number
  /** Webhook secret and API key are set on the server. */
  inboundReady: boolean
  lastInboundAt: string | null
  forwardedThisMonth: number
  enquiryEmailMode: EnquiryEmailMode
  quietHoursEnabled: boolean
  quietStartHour: number
  quietEndHour: number
  enquiryDailyInstantCap: number
  reviewReminderEnabled: boolean
  reviewMinCount: number
  reviewWaitDays: number
  reviewCooldownDays: number
  devAlertCooldownHours: number
  securityNotifyOwner: boolean
  securityNotifyDeveloper: boolean
}

export type InboundStatus = 'Forwarded' | 'Held' | 'Spam' | 'Failed' | 'Dismissed'

/** An email sent to lienhe@…, as listed in Hộp thư → Email. */
export interface AdminInboundEmail {
  id: number
  fromAddress: string
  fromName: string | null
  toAddress: string
  subject: string
  preview: string | null
  attachmentNames: string[]
  checks: string | null
  status: InboundStatus
  reason: string | null
  forwardedTo: string[]
  forwardedAt: string | null
  /** The original is still kept, so it can be forwarded from here. */
  canForward: boolean
  createdAt: string
}

export type AdminRole = 'Owner' | 'Developer' | 'Staff'

export interface AdminMe {
  email: string
  name: string
  twoFactorEnabled: boolean
  roles: string[]
  /** One of avatarChoices; null is the gym's logo. */
  avatar: string | null
  recoveryEmail: string | null
  /** Where a password reset link goes; null means it can't be sent anywhere yet. */
  resetEmail: string | null
}

/** Who is emailed about new-device sign-ins and admin account changes. */
export type AccountActivityEmails = 'Developer' | 'SecurityList' | 'Off'

export interface SecuritySettings {
  wrongPasswordAlertThreshold: number
  rateLimitAlertThreshold: number
  securityNotifyOwner: boolean
  securityNotifyDeveloper: boolean
  accountActivityEmails: AccountActivityEmails
}

export interface SecurityEvent {
  id: number
  at: string
  kind: string
  actorEmail: string
  actorName: string
  summary: string
  device: string | null
  ip: string | null
}

export interface AdminSecurityOverview {
  formSpam7d: number
  emailSpam7d: number
  failedLogins7d: number
  rateLimits7d: number
  totalAccounts: number
  twoFactorEnabledCount: number
  lockedAccountsCount: number
  blockedSendersCount: number
  unreadCriticalAlerts: number
  settings: SecuritySettings
  events: SecurityEvent[]
  lastBackupAt: string | null
  lastBackupBy: string | null
}

export interface AdminAccount {
  id: string
  email: string
  name: string
  role: AdminRole
  twoFactorEnabled: boolean
  isLockedOut: boolean
  lastLoginAt: string | null
  isSelf: boolean
  avatar: string | null
}

export const emptyText = (): LocalizedText => ({ vi: '', en: '', zh: '' })
