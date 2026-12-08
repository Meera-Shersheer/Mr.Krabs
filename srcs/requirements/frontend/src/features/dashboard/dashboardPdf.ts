const MARGIN_MM = 10;
const GAP_MM = 4;
const RENDER_WIDTH_PX = 900;

async function renderSection(
	html2canvas: typeof import("html2canvas").default,
	element: HTMLElement
): Promise<HTMLCanvasElement> {
	return html2canvas(element, {
		backgroundColor: "#ffffff",
		scale: 2,
		useCORS: true,
		windowWidth: RENDER_WIDTH_PX,
		onclone: (clonedDocument, clonedElement) => {
			clonedElement.style.width = `${RENDER_WIDTH_PX}px`;
			clonedElement.style.maxWidth = "none";
			clonedElement
				.querySelectorAll<HTMLDetailsElement>("details")
				.forEach((details) => {
					details.open = true;
				});

			const style = clonedDocument.createElement("style");
			style.textContent = `
				* { animation: none !important; transition: none !important; }
				body { line-height: 1.5; }
				p, td, th, li, span, h1, h2, h3, h4 { line-height: 1.5 !important; }
			`;
			clonedDocument.head.appendChild(style);
		},
	});
}

export async function downloadDashboardPdf(
	element: HTMLElement,
	filename: string
): Promise<void> {
	const [{ default: html2canvas }, { jsPDF }] = await Promise.all([
		import("html2canvas"),
		import("jspdf"),
	]);

	await document.fonts.ready;

	const markedSections = Array.from(
		element.querySelectorAll<HTMLElement>("[data-pdf-section]")
	);
	const sections = markedSections.length > 0 ? markedSections : [element];

	const pdf = new jsPDF("p", "mm", "a4");
	const contentWidth = pdf.internal.pageSize.getWidth() - MARGIN_MM * 2;
	const contentHeight = pdf.internal.pageSize.getHeight() - MARGIN_MM * 2;
	const bottom = MARGIN_MM + contentHeight;
	let y = MARGIN_MM;

	for (const section of sections) {
		const canvas = await renderSection(html2canvas, section);
		if (canvas.width === 0 || canvas.height === 0) {
			continue;
		}

		const heightMm = (canvas.height * contentWidth) / canvas.width;
		if (heightMm <= contentHeight) {
			if (y + heightMm > bottom) {
				pdf.addPage();
				y = MARGIN_MM;
			}

			pdf.addImage(
				canvas.toDataURL("image/jpeg", 0.95),
				"JPEG",
				MARGIN_MM,
				y,
				contentWidth,
				heightMm,
				undefined,
				"FAST"
			);
			y += heightMm + GAP_MM;
			continue;
		}

		if (y > MARGIN_MM) {
			pdf.addPage();
			y = MARGIN_MM;
		}

		const pixelsPerMm = canvas.width / contentWidth;
		const sliceHeightPx = Math.floor(contentHeight * pixelsPerMm);
		for (let offset = 0; offset < canvas.height; offset += sliceHeightPx) {
			if (offset > 0) {
				pdf.addPage();
				y = MARGIN_MM;
			}

			const currentSliceHeight = Math.min(
				sliceHeightPx,
				canvas.height - offset
			);
			const slice = document.createElement("canvas");
			slice.width = canvas.width;
			slice.height = currentSliceHeight;
			const context = slice.getContext("2d");
			if (!context) {
				throw new Error("Could not prepare a page of the PDF report.");
			}
			context.drawImage(
				canvas,
				0,
				offset,
				canvas.width,
				currentSliceHeight,
				0,
				0,
				canvas.width,
				currentSliceHeight
			);

			const sliceHeightMm = currentSliceHeight / pixelsPerMm;
			pdf.addImage(
				slice.toDataURL("image/jpeg", 0.95),
				"JPEG",
				MARGIN_MM,
				y,
				contentWidth,
				sliceHeightMm,
				undefined,
				"FAST"
			);
			y += sliceHeightMm + GAP_MM;
		}
	}

	pdf.save(filename);
}
