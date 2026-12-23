import type { DeckHtml } from '../../lib/api';

/** The server builds the slides once for the PDF and the web, and HTML-encodes every value (StudioDeck.cs). */
export function DeckStyles({ deck }: { deck: DeckHtml }) {
  return <style>{deck.css}</style>;
}

export function DeckSlide({ html }: { html: string }) {
  return <div className="overflow-hidden rounded-2xl shadow-sm" dangerouslySetInnerHTML={{ __html: html }} />;
}
