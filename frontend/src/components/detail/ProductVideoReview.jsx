import { useEffect, useRef } from 'react'
import { Film, PlayCircle } from 'lucide-react'
import videojs from 'video.js'
import 'video.js/dist/video-js.css'

const CATEGORY_VIDEO_META = {
  'dien-thoai': {
    src: 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerBlazes.mp4',
    duration: '04:15',
    subtitle: 'Đánh giá camera, hiệu năng chip & thời lượng pin thực tế',
  },
  laptop: {
    src: 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerEscapes.mp4',
    duration: '06:20',
    subtitle: 'Trải nghiệm màn hình, tản nhiệt và hiệu năng đa nhiệm',
  },
  'may-tinh-bang': {
    src: 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerFun.mp4',
    duration: '03:45',
    subtitle: 'Thử nghiệm ghi chú, giải trí 120Hz và đa nhiệm chia đôi màn hình',
  },
  'dong-ho-thong-minh': {
    src: 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerJoyrides.mp4',
    duration: '03:10',
    subtitle: 'Kiểm tra cảm biến sức khỏe, GPS và độ sáng ngoài trời',
  },
  'phu-kien': {
    src: 'https://commondatastorage.googleapis.com/gtv-videos-bucket/sample/ForBiggerMeltdowns.mp4',
    duration: '02:50',
    subtitle: 'Mở hộp, đo công suất thực tế và độ hoàn thiện phụ kiện',
  },
}

const DEFAULT_VIDEO_META = CATEGORY_VIDEO_META['dien-thoai']

function ProductVideoReview({ product }) {
  const containerRef = useRef(null)
  const playerRef = useRef(null)
  const meta = CATEGORY_VIDEO_META[product.categorySlug] || DEFAULT_VIDEO_META

  useEffect(() => {
    const container = containerRef.current
    if (!container) return undefined

    const videoEl = document.createElement('video-js')
    videoEl.classList.add('vjs-big-play-centered', 'vjs-theme-mach')
    videoEl.setAttribute('aria-label', `Video đánh giá ${product.name}`)
    container.innerHTML = ''
    container.appendChild(videoEl)

    const player = videojs(videoEl, {
      controls: true,
      responsive: true,
      fluid: true,
      preload: 'metadata',
      playbackRates: [0.75, 1, 1.25, 1.5],
      poster: product.thumbnailUrl,
      sources: [{ src: meta.src, type: 'video/mp4' }],
    })
    playerRef.current = player

    return () => {
      if (playerRef.current && !playerRef.current.isDisposed()) {
        playerRef.current.dispose()
      }
      playerRef.current = null
      if (container) container.innerHTML = ''
    }
  }, [meta.src, product.name, product.thumbnailUrl])

  return (
    <div className="detail-card-panel detail-video-panel">
      <div className="detail-panel-header">
        <div>
          <h2>
            <PlayCircle size={18} style={{ verticalAlign: '-3px', marginRight: '6px' }} />
            Video Review sản phẩm
          </h2>
          <p>{meta.subtitle}</p>
        </div>
        <span className="detail-video-badge">
          <Film size={13} />
          VideoJS · {meta.duration}
        </span>
      </div>

      <div className="detail-video-shell" data-vjs-player="" ref={containerRef} />

      <div className="detail-video-caption">
        <span>Trên tay nhanh {product.name} — Hỗ trợ tua tốc độ 0.75x đến 1.5x & toàn màn hình.</span>
      </div>
    </div>
  )
}

export default ProductVideoReview
