export interface ResolvedEmbed {
  embedUrl: string
  aspect: 'video' | 'vertical' | 'post'
  autoThumb?: string
}

/**
 * Resolves a specific social post or video URL into a safe official iframe embed URL.
 * Bare profile/channel URLs return null so they stay clean external links rather than broken iframes.
 */
/** Facebook's post plugin won't render narrower than this; smaller screens scale it down instead. */
export const FB_POST_MIN = 350

export function resolveSocialEmbed(rawUrl: string, width = 500): ResolvedEmbed | null {
  // Facebook plugins render at a fixed pixel width, so build them for the space actually available.
  const fbWidth = Math.round(Math.min(Math.max(width, FB_POST_MIN), 560))
  let u: URL
  try { u = new URL(rawUrl.trim()) }
  catch { return null }
  if (u.protocol !== 'https:' && u.protocol !== 'http:') return null

  const host = u.hostname.replace(/^www\./, '').toLowerCase()
  const path = u.pathname

  if (host === 'youtu.be') {
    const id = path.split('/').filter(Boolean)[0]
    if (!id) return null
    return {
      embedUrl: `https://www.youtube-nocookie.com/embed/${encodeURIComponent(id)}?rel=0`,
      aspect: 'video',
      autoThumb: `https://i.ytimg.com/vi/${encodeURIComponent(id)}/hqdefault.jpg`,
    }
  }

  if (host === 'youtube.com' || host === 'm.youtube.com') {
    if (path.startsWith('/shorts/')) {
      const id = path.split('/').filter(Boolean)[1]
      if (!id) return null
      return {
        embedUrl: `https://www.youtube-nocookie.com/embed/${encodeURIComponent(id)}?rel=0`,
        aspect: 'vertical',
        autoThumb: `https://i.ytimg.com/vi/${encodeURIComponent(id)}/hqdefault.jpg`,
      }
    }
    const id = u.searchParams.get('v')
    if (!id) return null
    return {
      embedUrl: `https://www.youtube-nocookie.com/embed/${encodeURIComponent(id)}?rel=0`,
      aspect: 'video',
      autoThumb: `https://i.ytimg.com/vi/${encodeURIComponent(id)}/hqdefault.jpg`,
    }
  }

  if (host === 'tiktok.com' || host === 'm.tiktok.com') {
    const match = path.match(/\/video\/(\d+)/)
    if (!match?.[1]) return null
    // The v1 player scales with its frame (the old embed/v2 page has a fixed size).
    return {
      embedUrl: `https://www.tiktok.com/player/v1/${match[1]}?description=1&rel=0&music_info=1`,
      aspect: 'vertical',
    }
  }

  if (host === 'instagram.com') {
    const match = path.match(/^\/(p|reel)\/([A-Za-z0-9_-]+)/)
    if (!match?.[1] || !match[2]) return null
    return {
      embedUrl: `https://www.instagram.com/${match[1]}/${match[2]}/embed/captioned/`,
      aspect: match[1] === 'reel' ? 'vertical' : 'post',
    }
  }

  if (host === 'facebook.com' || host === 'm.facebook.com' || host === 'fb.watch') {
    if (host === 'fb.watch' && path.length > 1) {
      return {
        embedUrl: `https://www.facebook.com/plugins/video.php?href=${encodeURIComponent(u.href)}&show_text=false&width=${fbWidth}`,
        aspect: 'video',
      }
    }
    const isReel = path.includes('/reel/')
    const isVideo = isReel || path.includes('/videos/') || path.includes('/watch')
    const isPost = path.includes('/permalink.php') && u.searchParams.has('story_fbid')
      || path.includes('/posts/')
      || path.includes('/photo')
    if (!isVideo && !isPost) return null
    return {
      embedUrl: isVideo
        ? `https://www.facebook.com/plugins/video.php?href=${encodeURIComponent(u.href)}&show_text=false&width=${fbWidth}`
        : `https://www.facebook.com/plugins/post.php?href=${encodeURIComponent(u.href)}&show_text=true&width=${fbWidth}`,
      aspect: isReel ? 'vertical' : isVideo ? 'video' : 'post',
    }
  }

  return null
}
