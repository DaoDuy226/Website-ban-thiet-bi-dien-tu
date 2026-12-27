import { useEffect, useRef } from 'react'
import { Film, PlayCircle } from 'lucide-react'
import videojs from 'video.js'
import 'video.js/dist/video-js.css'

const SAMPLE_VIDEO_META = {
  'dien-thoai': {
    src: 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerBlazes.mp4',
    duration: '00:15',
  },
  laptop: {
    src: 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerEscapes.mp4',
    duration: '00:15',
  },
  'may-tinh-bang': {
    src: 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerFun.mp4',
    duration: '01:00',
  },
  'dong-ho-thong-minh': {
    src: 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerJoyrides.mp4',
    duration: '00:15',
  },
  'phu-kien': {
    src: 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerMeltdowns.mp4',
    duration: '00:15',
  },
}

const DEFAULT_SAMPLE_META = SAMPLE_VIDEO_META['dien-thoai']

function inferVideoMimeType(url) {
  const clean = String(url || '').split('?')[0].toLowerCase()
  if (clean.endsWith('.webm')) return 'video/webm'
  if (clean.endsWith('.ogg') || clean.endsWith('.ogv')) return 'video/ogg'
  return 'video/mp4'
}

function ProductVideoReview({ product }) {
  const containerRef = useRef(null)
  const playerRef = useRef(null)
  const hasRealVideo = Boolean(product.videoUrl)
  const sampleMeta = SAMPLE_VIDEO_META[product.categorySlug] || DEFAULT_SAMPLE_META
  const videoSrc = hasRealVideo ? product.videoUrl : sampleMeta.src

  useEffect(() => {
    const container = containerRef.current
    if (!container) return undefined

    const videoEl = document.createElement('video-js')
    videoEl.classList.add('vjs-big-play-centered', 'vjs-theme-mach')
    videoEl.setAttribute(
      'aria-label',
      hasRealVideo ? `Video sản phẩm ${product.name}` : `Video minh họa trình phát cho ${product.name}`,
    )
    container.innerHTML = ''
    container.appendChild(videoEl)

    const player = videojs(videoEl, {
      controls: true,
      responsive: true,
      fluid: true,
      preload: 'metadata',
      playbackRates: [0.75, 1, 1.25, 1.5],
      poster: product.thumbnailUrl || undefined,
      sources: [{ src: videoSrc, type: inferVideoMimeType(videoSrc) }],
    })
    playerRef.current = player

    return () => {
      const instance = playerRef.current
      playerRef.current = null
      if (instance && !instance.isDisposed()) {
        try {
          instance.dispose()
        } catch {
          // Bỏ qua nếu VideoJS đang hủy đồng thời khi đổi sản phẩm nhanh
        }
      }
      if (container) container.innerHTML = ''
    }
  }, [hasRealVideo, product.name, product.thumbnailUrl, videoSrc])

  return (
    <div className="detail-card-panel detail-video-panel">
      <div className="detail-panel-header">
        <div>
          <h2>
            <PlayCircle size={18} style={{ verticalAlign: '-3px', marginRight: '6px' }} />
            {hasRealVideo ? 'Video Review sản phẩm' : 'Video minh họa sản phẩm'}
          </h2>
          <p>
            {hasRealVideo
              ? `Trên tay & trải nghiệm thực tế ${product.name}`
              : `Video mẫu minh họa giao diện phát VideoJS (không phải video quay thực tế của ${product.name})`}
          </p>
        </div>
        <span className="detail-video-badge">
          <Film size={13} />
          {hasRealVideo ? 'VideoJS' : `VideoJS · Minh họa (${sampleMeta.duration})`}
        </span>
      </div>

      <div className="detail-video-shell" data-vjs-player="" ref={containerRef} />

      <div className="detail-video-caption">
        <span>
          {hasRealVideo
            ? `Video thực tế ${product.name} — Hỗ trợ tua tốc độ 0.75x đến 1.5x & toàn màn hình.`
            : 'Nguồn phát mẫu minh họa (commondatastorage.googleapis.com) — Hỗ trợ tua tốc độ 0.75x đến 1.5x & toàn màn hình.'}
        </span>
      </div>
    </div>
  )
}

export default ProductVideoReview
