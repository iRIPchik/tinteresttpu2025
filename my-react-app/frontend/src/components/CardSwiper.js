import React, { useEffect, useRef, useState } from 'react';

export default function CardSwiper({ cards }) {
  const sectionTitle = 'Когда будет полезно';
  const sectionRef = useRef(null);
  const titleWrapRef = useRef(null);
  const viewportRef = useRef(null);
  const trackRef = useRef(null);
  const rafRef = useRef(0);
  const maxScrollRef = useRef(0);
  const progressRef = useRef(0);
  const targetProgressRef = useRef(0);
  const renderProgressRef = useRef(0);
  const isLockedRef = useRef(false);
  const lockAnchorYRef = useRef(0);
  const lastScrollYRef = useRef(0);
  const lastTopRef = useRef(0);
  const scrollLockStylesRef = useRef({
    active: false,
    htmlOverflow: '',
    bodyOverflow: '',
    bodyPaddingRight: '',
    htmlOverscrollBehaviorY: '',
    bodyOverscrollBehaviorY: '',
  });

  const [isMobile, setIsMobile] = useState(() => {
    if (typeof window !== 'undefined') return window.innerWidth < 640;
    return false;
  });
  const [cardWidth, setCardWidth] = useState(0);
  const [cardHeight, setCardHeight] = useState(0);
  const [trackGap, setTrackGap] = useState(32);

  useEffect(() => {
    const designViewportWidth = 1920;
    const designContainerWidth = 1464;
    const designGap = 32;
    const designCardWidth = (designContainerWidth - designGap * 2) / 3;
    const designCardHeight = 561;
    const visibleCards = 3;
    const maxWheelStep = 140;
    const lockTolerance = 2;
    const edgeEpsilon = 1;
    const triggerLine = 0;
    const lineHeightUnit = 16;

    const normalizeWheelDelta = (event) => {
      const base = Math.abs(event.deltaX) > Math.abs(event.deltaY) ? event.deltaX : event.deltaY;

      if (event.deltaMode === 1) return base * lineHeightUnit;
      if (event.deltaMode === 2) return base * window.innerHeight;

      return base;
    };

    const applyProgress = () => {
      if (!trackRef.current) return;
      trackRef.current.style.transform = `translate3d(-${renderProgressRef.current / 16}rem, 0, 0)`;
    };

    const animate = () => {
      const current = renderProgressRef.current;
      const target = targetProgressRef.current;
      const diff = target - current;

      if (Math.abs(diff) < 0.2) {
        renderProgressRef.current = target;
        applyProgress();
        rafRef.current = 0;
        return;
      }

      renderProgressRef.current = current + diff * 0.22;
      applyProgress();
      rafRef.current = requestAnimationFrame(animate);
    };

    const scheduleApply = () => {
      if (rafRef.current) return;
      rafRef.current = requestAnimationFrame(animate);
    };

    const lockPageScroll = () => {
      if (scrollLockStylesRef.current.active) return;

      const html = document.documentElement;
      const body = document.body;
      const scrollbarWidth = window.innerWidth - html.clientWidth;

      scrollLockStylesRef.current = {
        active: true,
        htmlOverflow: html.style.overflow,
        bodyOverflow: body.style.overflow,
        bodyPaddingRight: body.style.paddingRight,
        htmlOverscrollBehaviorY: html.style.overscrollBehaviorY,
        bodyOverscrollBehaviorY: body.style.overscrollBehaviorY,
      };

      html.style.overflow = 'hidden';
      body.style.overflow = 'hidden';
      html.style.overscrollBehaviorY = 'none';
      body.style.overscrollBehaviorY = 'none';
      if (scrollbarWidth > 0) {
        body.style.paddingRight = `${scrollbarWidth / 16}rem`;
      }
    };

    const unlockPageScroll = () => {
      if (!scrollLockStylesRef.current.active) return;

      const html = document.documentElement;
      const body = document.body;

      html.style.overflow = scrollLockStylesRef.current.htmlOverflow;
      body.style.overflow = scrollLockStylesRef.current.bodyOverflow;
      body.style.paddingRight = scrollLockStylesRef.current.bodyPaddingRight;
      html.style.overscrollBehaviorY = scrollLockStylesRef.current.htmlOverscrollBehaviorY;
      body.style.overscrollBehaviorY = scrollLockStylesRef.current.bodyOverscrollBehaviorY;

      scrollLockStylesRef.current.active = false;
    };

    const unlock = () => {
      isLockedRef.current = false;
      lockAnchorYRef.current = 0;
      unlockPageScroll();
      lastScrollYRef.current = window.scrollY;
      lastTopRef.current = titleWrapRef.current?.getBoundingClientRect().top || 0;
    };

    const measure = () => {
      if (!sectionRef.current || !viewportRef.current) return;

      const mobile = window.innerWidth < 640;
      setIsMobile(mobile);

      if (mobile) {
        maxScrollRef.current = 0;
        progressRef.current = 0;
        targetProgressRef.current = 0;
        renderProgressRef.current = 0;
        unlock();
        if (trackRef.current) {
          trackRef.current.style.width = 'auto';
          trackRef.current.style.transform = 'translate3d(0rem, 0, 0)';
        }
        setCardWidth(0);
        setCardHeight(0);
        setTrackGap(32);
        return;
      }

      const viewportWidth = viewportRef.current?.clientWidth || 0;
      const trackNode = trackRef.current;
      const cardCount = cards?.length || 0;
      if (!viewportWidth || !cardCount || !trackNode) return;

      const viewportScale = window.innerWidth / designViewportWidth;
      let nextGap = designGap * viewportScale;
      let nextCardWidth = designCardWidth * viewportScale;
      let nextCardHeight = designCardHeight * viewportScale;

      const requiredWidth = nextCardWidth * visibleCards + nextGap * (visibleCards - 1);
      if (requiredWidth > viewportWidth) {
        const fitScale = viewportWidth / requiredWidth;
        nextGap *= fitScale;
        nextCardWidth *= fitScale;
        nextCardHeight *= fitScale;
      }

      const totalTrackWidth = cardCount * nextCardWidth + (cardCount - 1) * nextGap;
      const nextMaxScroll = Math.max(0, totalTrackWidth - viewportWidth);

      maxScrollRef.current = nextMaxScroll;
      progressRef.current = Math.min(progressRef.current, nextMaxScroll);
      targetProgressRef.current = progressRef.current;
      renderProgressRef.current = progressRef.current;
      setCardWidth(nextCardWidth);
      setCardHeight(nextCardHeight);
      setTrackGap(nextGap);
      trackNode.style.width = `${totalTrackWidth / 16}rem`;

      if (nextMaxScroll <= 0) unlock();
      applyProgress();
    };

    const lockToSectionTop = (sectionTop, line) => {
      const anchorY = Math.round(window.scrollY + (sectionTop - line));
      if (Math.abs(window.scrollY - anchorY) > lockTolerance) {
        window.scrollTo({ top: anchorY, behavior: 'auto' });
      }
      lockAnchorYRef.current = anchorY;
      isLockedRef.current = true;
      lockPageScroll();
      lastScrollYRef.current = anchorY;
      lastTopRef.current = line;
    };

    const onWheel = (event) => {
      if (window.innerWidth < 640 || maxScrollRef.current <= 0) return;
      if (!sectionRef.current) return;

      const rawDelta = normalizeWheelDelta(event);
      if (rawDelta === 0) return;

      const delta = Math.max(-maxWheelStep, Math.min(rawDelta, maxWheelStep));
      const rect = sectionRef.current.getBoundingClientRect();
      const titleRect = titleWrapRef.current?.getBoundingClientRect();
      const top = titleRect ? titleRect.top : rect.top;
      const bottom = rect.bottom;
      const predictedTop = top - rawDelta;
      const movingDown = delta > 0;
      const movingUp = delta < 0;
      const isNearTrigger = top <= lockTolerance && top >= -lockTolerance;

      if (isLockedRef.current) {
        if (bottom <= 0 || top >= window.innerHeight) {
          unlock();
          return;
        }

        const current = progressRef.current;
        const max = maxScrollRef.current;
        const unclamped = current + delta;
        const next = Math.max(0, Math.min(unclamped, max));
        const pushingPastEnd = movingDown && current >= max - edgeEpsilon && unclamped > max + edgeEpsilon;
        const pushingPastStart = movingUp && current <= edgeEpsilon && unclamped < -edgeEpsilon;

        if (pushingPastEnd || pushingPastStart) {
          unlock();
          return;
        }

        event.preventDefault();

        progressRef.current = next;
        targetProgressRef.current = next;
        scheduleApply();
        return;
      }

      const willCrossFromDown =
        movingDown &&
        top > triggerLine + lockTolerance &&
        predictedTop <= triggerLine + lockTolerance;
      const willCrossFromUp =
        movingUp &&
        top < triggerLine - lockTolerance &&
        predictedTop >= triggerLine - lockTolerance &&
        progressRef.current > 0;
      const canLockDown =
        progressRef.current < maxScrollRef.current &&
        (willCrossFromDown || (movingDown && isNearTrigger));
      const canLockUp =
        progressRef.current > 0 &&
        (willCrossFromUp || (movingUp && isNearTrigger));

      if (!(canLockDown || canLockUp)) return;

      event.preventDefault();
      const alignDelta = top - triggerLine;
      lockToSectionTop(top, triggerLine);

      const alignConsumed = Math.min(Math.abs(alignDelta), Math.abs(delta));
      const remainder = delta - Math.sign(delta) * alignConsumed;
      const current = progressRef.current;
      const max = maxScrollRef.current;
      progressRef.current = Math.max(0, Math.min(current + remainder, max));
      targetProgressRef.current = progressRef.current;
      scheduleApply();
    };

    const runScrollFallback = () => {
      if (window.innerWidth < 640 || maxScrollRef.current <= 0) return;
      if (!sectionRef.current) return;

      const rect = sectionRef.current.getBoundingClientRect();
      const titleRect = titleWrapRef.current?.getBoundingClientRect();
      const top = titleRect ? titleRect.top : rect.top;
      const y = window.scrollY;
      const prevY = lastScrollYRef.current;
      const prevTop = lastTopRef.current;
      const movingDown = y > prevY + 0.5;
      const movingUp = y < prevY - 0.5;
      const isNearTrigger = top <= lockTolerance && top >= -lockTolerance;

      if (isLockedRef.current) {
        lastScrollYRef.current = y;
        lastTopRef.current = top;
        return;
      }

      const crossedDown =
        movingDown &&
        prevTop > triggerLine + lockTolerance &&
        top <= triggerLine + lockTolerance;
      const crossedUp =
        movingUp &&
        prevTop < triggerLine - lockTolerance &&
        top >= triggerLine - lockTolerance;
      const canLockDown =
        progressRef.current < maxScrollRef.current &&
        (crossedDown || (movingDown && isNearTrigger));
      const canLockUp =
        progressRef.current > 0 &&
        (crossedUp || (movingUp && isNearTrigger));

      if (canLockDown || canLockUp) {
        lockToSectionTop(top, triggerLine);
      }

      lastScrollYRef.current = window.scrollY;
      lastTopRef.current = getCurrentTop();
    };

    const onScroll = () => {
      runScrollFallback();
    };

    const getCurrentTop = () => {
      const titleTop = titleWrapRef.current?.getBoundingClientRect().top;
      if (typeof titleTop === 'number') return titleTop;
      return sectionRef.current?.getBoundingClientRect().top ?? 0;
    };

    measure();
    lastScrollYRef.current = window.scrollY;
    lastTopRef.current = getCurrentTop();
    window.addEventListener('resize', measure);
    window.addEventListener('load', measure);
    window.addEventListener('wheel', onWheel, { passive: false });
    window.addEventListener('scroll', onScroll, { passive: true });

    return () => {
      if (rafRef.current) cancelAnimationFrame(rafRef.current);
      unlockPageScroll();
      window.removeEventListener('resize', measure);
      window.removeEventListener('load', measure);
      window.removeEventListener('wheel', onWheel);
      window.removeEventListener('scroll', onScroll);
    };
  }, [cards]);

  if (!cards || cards.length === 0) return null;

  if (isMobile) {
    return (
      <section className="relative bg-[#FFFAF5] pt-0 pb-0">
        <div className="layout-12 mx-auto mb-[clamp(0.625rem,3.0556vw,0.875rem)]">
          <h3 className="flex items-center justify-center text-[clamp(1.125rem,5.5556vw,1.5rem)] md:text-[clamp(1.5rem,2.2vw,3.125rem)] font-bold text-[#2A2422] font-tt-norms leading-normal tracking-[0]">
            {sectionTitle}
          </h3>
        </div>
        <div className="layout-12 mx-auto flex flex-col items-center gap-[clamp(0.375rem,1.9444vw,0.5625rem)]">
          {cards.map((card) => (
            <div
              key={card.id}
              className="flex flex-col items-center w-[clamp(13.625rem,65vw,15rem)] h-[clamp(16.375rem,78.0833vw,18.25rem)] rounded-[clamp(0.25rem,1.3917vw,0.5rem)] border-2 border-[#FF6B35] bg-[#FFFAF5] px-[clamp(0.875rem,4.3833vw,1.125rem)] pt-[clamp(1.25rem,6.4889vw,1.75rem)] pb-[clamp(1.25rem,6.4889vw,1.75rem)] shadow-sm"
            >
              <div className="mb-[clamp(0.875rem,4.5917vw,1.25rem)] flex w-full items-center justify-center">
                <img
                  src={card.img}
                  alt={card.text}
                  className="pointer-events-none w-full h-[clamp(10.5rem,52.7333vw,12.5rem)] object-contain"
                />
              </div>
              <p className="m-0 w-full whitespace-pre-line text-left font-tt-norms font-medium text-[#1A1A1A] text-[clamp(0.875rem,4.4444vw,1rem)] leading-[0.9] tracking-[0.00625rem]">
                {card.text}
              </p>
            </div>
          ))}
        </div>
      </section>
    );
  }

  return (
    <section ref={sectionRef} className="relative overflow-x-hidden bg-[#FFFAF5] pt-0 pb-4 md:pt-0 md:pb-0">
      <div className="flex flex-col">
        <div ref={titleWrapRef} className="layout-12 mx-auto home-title-gap">
          <h3 className="section-title-main">
            {sectionTitle}
          </h3>
        </div>

        <div ref={viewportRef} className="layout-12 mx-auto overflow-hidden">
          <div
            ref={trackRef}
            className="flex flex-nowrap items-stretch will-change-transform"
            style={{ transform: 'translate3d(0rem, 0, 0)', gap: `${trackGap / 16}rem` }}
          >
            {cards.map((card) => (
              <div
                key={card.id}
                style={{
                  width: cardWidth ? `${cardWidth / 16}rem` : 'calc((100% - 4rem) / 3)',
                  height: cardHeight ? `${cardHeight / 16}rem` : 'auto',
                }}
                className="flex-shrink-0 rounded-2xl border-2 border-[#FF6B35] bg-[#FFFAF5] p-6 shadow-sm transition-shadow hover:shadow-md"
              >
                <div className="flex h-full flex-col">
                  <div className="flex flex-1 items-center justify-center">
                    <img
                      src={card.img}
                      alt={card.text}
                      className="pointer-events-none max-h-[100%] w-full object-contain"
                    />
                  </div>
                  <p className="w-full whitespace-pre-line font-tt-norms font-medium text-[#1A1A1A] text-[clamp(0.875rem,1.35vw,1.375rem)] lg:text-[clamp(1rem,1.35vw,2rem)] leading-tight lg:leading-[1] tracking-[0.0125rem]">
                    {card.text}
                  </p>
                </div>
              </div>
            ))}
          </div>
        </div>
      </div>
    </section>
  );
}
