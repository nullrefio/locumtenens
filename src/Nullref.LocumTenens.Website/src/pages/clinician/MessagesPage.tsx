import { MessagesPane } from '../../components/Messages'

export function ClinicianMessagesPage() {
  return (
    <div className="container dash">
      <div className="section-head">
        <div>
          <h1 style={{ fontSize: 22 }}>Messages</h1>
          <p>Direct threads with the facilities you have applied to. No agency in between.</p>
        </div>
      </div>
      <MessagesPane basePath="/clinician/messages" />
    </div>
  )
}
