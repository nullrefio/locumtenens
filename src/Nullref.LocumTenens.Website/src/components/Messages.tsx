import { useEffect, useRef, useState } from 'react'
import { useNavigate, useParams } from 'react-router-dom'
import { Icon } from './Icons'
import { EmptyState, Notice, SkeletonLines, TextArea } from './ui'
import { useToken } from '../auth/auth'
import {
  fetchConversation,
  fetchConversations,
  markConversationRead,
  sendMessage,
  setConversationArchived,
} from '../lib/api'
import { formatMessageTime, initials } from '../lib/format'
import { clinicianProfilePath } from '../lib/seo'
import type { Conversation, ConversationSummary } from '../lib/types'

const MESSAGE_MAX_LENGTH = 10000

/**
 * The messaging pane, shared by both sides of the platform.
 *
 * There is one component and one set of endpoints because the API resolves either
 * account type to the same `Party` row — a clinician and a facility user are
 * indistinguishable to the message service by design. A per-side copy of this would
 * be the same code twice with a different route prefix.
 */
export function MessagesPane({
  basePath,
  linkClinicianProfiles = false,
}: {
  basePath: string
  /**
   * The facility side only: next to the clinician's name in the open thread's header, a
   * small icon opens that clinician's public profile page (`/lt/{slug}`) in a new tab.
   * Off by default — the clinician's own inbox lists facility-user counterparts, who have
   * no such page.
   */
  linkClinicianProfiles?: boolean
}) {
  const token = useToken()
  const navigate = useNavigate()
  const { conversationId } = useParams()

  const [conversations, setConversations] = useState<ConversationSummary[] | null>(null)
  const [thread, setThread] = useState<Conversation | null>(null)
  const [loadingThread, setLoadingThread] = useState(false)
  const [body, setBody] = useState('')
  const [sending, setSending] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const bottomRef = useRef<HTMLDivElement>(null)

  useEffect(() => {
    if (!token) return
    let cancelled = false
    fetchConversations(token)
      .then((res) => {
        if (cancelled) return
        setConversations(res.items)
        // Opening the inbox with nothing selected lands on the newest thread rather
        // than an empty right-hand pane.
        if (!conversationId && res.items.length > 0) {
          navigate(`${basePath}/${res.items[0].conversationId}`, { replace: true })
        }
      })
      .catch((err: Error) => !cancelled && setError(err.message))
    return () => {
      cancelled = true
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [token])

  useEffect(() => {
    if (!token || !conversationId) {
      setThread(null)
      return
    }

    let cancelled = false
    setLoadingThread(true)

    // Opening a thread marks it read for this participant only — archiving and read
    // state are both per-participant, because filing a conversation away is a
    // statement about your own inbox.
    markConversationRead(token, conversationId)
      .then((result) => {
        if (cancelled) return
        setThread(result)
        setLoadingThread(false)
        setConversations((current) =>
          (current ?? []).map((x) => (x.conversationId === conversationId ? { ...x, unreadCount: 0 } : x)),
        )
      })
      .catch(() =>
        fetchConversation(token, conversationId)
          .then((result) => !cancelled && setThread(result))
          .catch((err: Error) => !cancelled && setError(err.message))
          .finally(() => !cancelled && setLoadingThread(false)),
      )

    return () => {
      cancelled = true
    }
  }, [token, conversationId])

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ block: 'end' })
  }, [thread?.messages.length])

  async function submit(event: React.FormEvent) {
    event.preventDefault()
    if (!token || !conversationId || !body.trim()) return

    setSending(true)
    setError(null)
    const draft = body
    setBody('')

    try {
      const message = await sendMessage(token, conversationId, draft)
      setThread((current) => (current ? { ...current, messages: [...current.messages, message] } : current))
      setConversations((current) =>
        (current ?? []).map((x) =>
          x.conversationId === conversationId
            ? { ...x, lastMessagePreview: draft, lastMessageTimestamp: message.sentTimestamp }
            : x,
        ),
      )
    } catch (err) {
      // Put the draft back rather than losing what they typed.
      setBody(draft)
      setError((err as Error).message)
    } finally {
      setSending(false)
    }
  }

  async function archive() {
    if (!token || !conversationId) return
    try {
      await setConversationArchived(token, conversationId, true)
      setConversations((current) => (current ?? []).filter((x) => x.conversationId !== conversationId))
      navigate(basePath, { replace: true })
    } catch (err) {
      setError((err as Error).message)
    }
  }

  if (conversations === null && error) {
    return <Notice tone="error">{error}</Notice>
  }

  if (conversations === null) {
    return (
      <div className="card card-pad">
        <SkeletonLines count={4} />
      </div>
    )
  }

  if (conversations.length === 0) {
    return (
      <div className="card">
        <EmptyState icon="mail" title="No conversations yet">
          When an application is made, a thread opens here automatically between the clinician and the facility.
        </EmptyState>
      </div>
    )
  }

  const others = thread?.participants.filter((p) => !p.isSelf) ?? []
  const threadClinicianSlug = others.find((p) => p.kind === 'clinician')?.clinicianSlug

  return (
    <>
      {error ? <Notice tone="error">{error}</Notice> : null}

      <div className="msg-layout" style={{ marginTop: error ? 14 : 0 }}>
        <div className="msg-list">
          {conversations.map((conversation) => {
            const counterparts = conversation.participants.filter((p) => !p.isSelf)
            const name = counterparts.map((p) => p.name).join(', ') || 'Former member'
            const organization = counterparts.find((p) => p.organization)?.organization

            const subline = [organization, conversation.subject].filter(Boolean).join(' \u00b7 ')

            // A `<button>` can't legally contain the profile-link `<a>` below, so this row is a
            // keyboard-operable div rather than the button it used to be.
            return (
              <div
                key={conversation.conversationId}
                role="button"
                tabIndex={0}
                className={`msg-item${conversation.conversationId === conversationId ? ' active' : ''}`}
                style={{ width: '100%', textAlign: 'left', border: 0, background: 'none', cursor: 'pointer' }}
                onClick={() => navigate(`${basePath}/${conversation.conversationId}`)}
                onKeyDown={(event) => {
                  if (event.key === 'Enter' || event.key === ' ') {
                    event.preventDefault()
                    navigate(`${basePath}/${conversation.conversationId}`)
                  }
                }}
              >
                <div className="msg-item-avatar-col">
                  <span className="msg-item-avatar" aria-hidden="true">
                    {initials(name)}
                  </span>
                </div>
                <div className="msg-item-body">
                  <div className="msg-item-top">
                    <span className="msg-item-name">{name}</span>
                    <span className="msg-item-time">{formatMessageTime(conversation.lastMessageTimestamp)}</span>
                  </div>
                  {subline ? <div className="msg-item-sub">{subline}</div> : null}
                  <div className="msg-item-preview-row">
                    <div className="msg-item-preview">{conversation.lastMessagePreview}</div>
                    {conversation.unreadCount > 0 ? (
                      <span className="msg-unread num">{conversation.unreadCount}</span>
                    ) : null}
                  </div>
                </div>
              </div>
            )
          })}
        </div>

        <div className="msg-thread">
          {loadingThread || !thread ? (
            <div style={{ padding: 20 }}>
              <SkeletonLines count={3} />
            </div>
          ) : (
            <>
              <div className="msg-thread-head">
                <div className="row" style={{ justifyContent: 'space-between' }}>
                  <div>
                    <span className="row" style={{ gap: 6, alignItems: 'center' }}>
                      <strong style={{ fontSize: 14.5 }}>
                        {others.map((p) => p.name).join(', ') || 'Former member'}
                      </strong>
                      {linkClinicianProfiles && threadClinicianSlug ? (
                        <a
                          href={clinicianProfilePath(threadClinicianSlug)}
                          target="_blank"
                          rel="noreferrer"
                          className="msg-item-profile-link"
                          title="Open this clinician's public profile"
                          aria-label="Open this clinician's public profile in a new tab"
                        >
                          <Icon name="externalLink" size={12} />
                        </a>
                      ) : null}
                    </span>
                    <div className="tiny muted">
                      {others.find((p) => p.organization)?.organization ?? ''}
                      {thread.subject ? ` · ${thread.subject}` : ''}
                    </div>
                  </div>
                  <button type="button" className="btn btn-ghost btn-sm" onClick={() => void archive()}>
                    <Icon name="archive" size={14} /> Archive
                  </button>
                </div>
              </div>

              <div className="msg-thread-body">
                {thread.messages.map((message) => (
                  <div key={message.messageId} className={`msg-bubble ${message.isFromSelf ? 'me' : 'them'}`}>
                    {!message.isFromSelf ? (
                      <div className="row" style={{ gap: 7, marginBottom: 5 }}>
                        <span
                          className="applicant-avatar"
                          style={{ width: 22, height: 22, fontSize: 10 }}
                          aria-hidden="true"
                        >
                          {initials(message.senderName)}
                        </span>
                        <strong className="tiny">{message.senderName}</strong>
                      </div>
                    ) : null}
                    <div style={{ whiteSpace: 'pre-wrap' }}>{message.body}</div>
                    <div className="msg-bubble-meta">{formatMessageTime(message.sentTimestamp)}</div>
                  </div>
                ))}
                <div ref={bottomRef} />
              </div>

              <form className="msg-compose" onSubmit={submit}>
                <div className="msg-compose-row">
                  <TextArea
                    className="msg-compose-input"
                    value={body}
                    onChange={(e) => setBody(e.target.value)}
                    rows={1}
                    maxLength={MESSAGE_MAX_LENGTH}
                    placeholder="Type a message…"
                    onKeyDown={(event) => {
                      // Enter sends, Shift+Enter breaks the line — the convention
                      // every messaging surface uses, so nobody has to learn it.
                      if (event.key === 'Enter' && !event.shiftKey) {
                        event.preventDefault()
                        void submit(event as unknown as React.FormEvent)
                      }
                    }}
                  />
                  <button
                    type="submit"
                    className="btn btn-primary msg-compose-send"
                    disabled={sending || !body.trim()}
                    aria-label="Send"
                  >
                    <Icon name="send" size={15} />
                  </button>
                </div>
                <div className="msg-compose-count num">
                  {body.length}/{MESSAGE_MAX_LENGTH} characters
                </div>
              </form>
            </>
          )}
        </div>
      </div>
    </>
  )
}
