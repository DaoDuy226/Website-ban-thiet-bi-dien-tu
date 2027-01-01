import { Award, Truck } from 'lucide-react'
import { formatMoney } from '../../data/orders'
import './loyalty.css'

const tiers = ['Bronze', 'Silver', 'Gold', 'Platinum']

export default function MemberTierCard({ profile }) {
  const progress = Math.max(0, Math.min(100, profile.progressPercent))
  return (
    <section className="loyalty-tier" data-tier={profile.tier} aria-labelledby="loyalty-tier-title">
      <div className="loyalty-tier-heading">
        <div><p>Hạng thành viên hiện tại</p><h2 id="loyalty-tier-title">{profile.tier}</h2></div>
        <Award size={34} aria-hidden="true" />
      </div>
      <ol aria-label="Các hạng thành viên" className="loyalty-tier-list">
        {tiers.map((tier) => <li key={tier} aria-current={tier === profile.tier ? 'step' : undefined}>{tier}</li>)}
      </ol>
      <p>Chi tiêu từ đơn đã giao <strong>{formatMoney(profile.totalSpent)}</strong></p>
      <progress aria-label="Tiến độ lên hạng" value={progress} max={100}>{progress}%</progress>
      <small>{profile.nextTier
        ? `Cần thêm ${formatMoney(profile.amountToNextTier)} để lên ${profile.nextTier}.`
        : 'Bạn đã đạt hạng thành viên cao nhất.'}</small>
      {profile.freeShippingUnlocked && <p className="loyalty-perk"><Truck size={17} /> Miễn phí vận chuyển theo hạng</p>}
      {profile.tier === 'Platinum' && <p className="loyalty-perk">Đảm bảo nhận voucher khi vòng quay còn ô thưởng khả dụng.</p>}
    </section>
  )
}
