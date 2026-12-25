import { ChevronLeft, ChevronRight } from "lucide-react";
import Link from "next/link";

interface PaginationProps {
  currentPage: number;
  totalPages: number;
  baseUrl?: string;
  onPageChange?: (page: number) => void;
  totalCount?: number;
  pageSize?: number;
}

export default function Pagination({
  currentPage,
  totalPages,
  baseUrl,
  onPageChange,
  totalCount,
  pageSize,
}: PaginationProps) {
  if (totalPages <= 1) return null;

  const getPageUrl = (page: number) => {
    if (!baseUrl) return "#";
    const separator = baseUrl.includes("?") ? "&" : "?";
    return `${baseUrl}${separator}page=${page}`;
  };

  const handlePageClick = (page: number) => {
    if (onPageChange) {
      onPageChange(page);
    }
  };

  const isFirstPage = currentPage === 1;
  const isLastPage = currentPage === totalPages;

  const renderPageButton = (page: number) => {
    const isActive = currentPage === page;
    const className = `tap flex size-10 items-center justify-center rounded-md transition-colors tabular-nums max-sm:min-w-11 pointer-coarse:min-w-11 ${
      isActive
        ? "bg-muted font-semibold text-foreground"
        : "text-muted-foreground hover:bg-muted hover:text-foreground"
    }`;

    if (onPageChange) {
      return (
        <button
          key={page}
          onClick={() => handlePageClick(page)}
          className={className}
        >
          {page}
        </button>
      );
    }

    return (
      <Link key={page} href={getPageUrl(page)} className={className}>
        {page}
      </Link>
    );
  };

  const renderPrevButton = () => {
    const className = `w-10 h-10 flex items-center justify-center rounded-md bg-hair text-muted-foreground transition-colors ${
      isFirstPage ? "opacity-50 pointer-events-none" : "hover:bg-border"
    }`;

    if (onPageChange) {
      return (
        <button
          onClick={() => handlePageClick(Math.max(1, currentPage - 1))}
          className={className}
          disabled={isFirstPage}
        >
          <ChevronLeft className="size-4" aria-hidden="true" />
        </button>
      );
    }

    return (
      <Link
        href={getPageUrl(Math.max(1, currentPage - 1))}
        className={className}
        aria-disabled={isFirstPage}
      >
        <ChevronLeft className="size-4" aria-hidden="true" />
      </Link>
    );
  };

  const renderNextButton = () => {
    const className = `w-10 h-10 flex items-center justify-center rounded-md bg-hair text-muted-foreground transition-colors ${
      isLastPage ? "opacity-50 pointer-events-none" : "hover:bg-border"
    }`;

    if (onPageChange) {
      return (
        <button
          onClick={() => handlePageClick(Math.min(totalPages, currentPage + 1))}
          className={className}
          disabled={isLastPage}
        >
          <ChevronRight className="size-4" aria-hidden="true" />
        </button>
      );
    }

    return (
      <Link
        href={getPageUrl(Math.min(totalPages, currentPage + 1))}
        className={className}
        aria-disabled={isLastPage}
      >
        <ChevronRight className="size-4" aria-hidden="true" />
      </Link>
    );
  };

  const showingSummary =
    totalCount !== undefined && pageSize !== undefined ? (
      <div className="text-sm text-muted-foreground mb-3 text-center">
        Showing {Math.min((currentPage - 1) * pageSize + 1, totalCount)}-
        {Math.min(currentPage * pageSize, totalCount)} of {totalCount}
      </div>
    ) : null;

  return (
    <div className="mt-8">
      {showingSummary}
      <div className="flex justify-center items-center gap-2">
        {renderPrevButton()}

        <div className="flex items-center gap-1">
          {Array.from({ length: totalPages }, (_, i) => i + 1).map((page) => {
            if (
              page === 1 ||
              page === totalPages ||
              (page >= currentPage - 1 && page <= currentPage + 1)
            ) {
              return renderPageButton(page);
            }

            if (page === currentPage - 2 || page === currentPage + 2) {
              return (
                <span key={page} className="text-muted-foreground px-1">
                  ...
                </span>
              );
            }

            return null;
          })}
        </div>

        {renderNextButton()}
      </div>
    </div>
  );
}
