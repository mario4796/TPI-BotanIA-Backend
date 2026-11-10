-- Catálogo inicial de especies conocidas en Argentina.
-- La búsqueda de especies usa garden.species.common_name como catálogo local.
-- ON CONFLICT DO NOTHING permite ejecutar este seed más de una vez.

INSERT INTO garden.species (
    scientific_name,
    common_name,
    category,
    description
)
VALUES
    ('Solanum lycopersicum', 'Tomate', 'vegetable', 'Hortaliza de huerta de estación cálida.'),
    ('Capsicum annuum', 'Morrón', 'vegetable', 'Pimiento dulce de huerta.'),
    ('Solanum melongena', 'Berenjena', 'vegetable', 'Hortaliza de estación cálida.'),
    ('Solanum tuberosum', 'Papa', 'vegetable', 'Tubérculo de cultivo subterráneo.'),
    ('Ipomoea batatas', 'Batata', 'vegetable', 'Raíz de cultivo cálido y suelo suelto.'),
    ('Zea mays', 'Choclo', 'vegetable', 'Cereal de verano cultivado para consumo fresco.'),
    ('Cucurbita maxima', 'Zapallo', 'vegetable', 'Cucurbitácea de fruto grande.'),
    ('Cucurbita moschata', 'Anco', 'vegetable', 'Zapallo de pulpa anaranjada.'),
    ('Cucurbita pepo', 'Zucchini', 'vegetable', 'Cucurbitácea de crecimiento rápido.'),
    ('Cucumis sativus', 'Pepino', 'vegetable', 'Hortaliza rastrera o trepadora.'),
    ('Daucus carota subsp. sativus', 'Zanahoria', 'vegetable', 'Raíz comestible de crecimiento moderado.'),
    ('Beta vulgaris', 'Remolacha', 'vegetable', 'Raíz comestible de color bordó.'),
    ('Raphanus sativus', 'Rabanito', 'vegetable', 'Raíz de crecimiento rápido.'),
    ('Brassica oleracea var. capitata', 'Repollo', 'vegetable', 'Hortaliza de hojas compactas.'),
    ('Brassica oleracea var. botrytis', 'Coliflor', 'vegetable', 'Hortaliza de inflorescencia blanca.'),
    ('Brassica oleracea var. italica', 'Brócoli', 'vegetable', 'Hortaliza de inflorescencia verde.'),
    ('Brassica oleracea var. gemmifera', 'Repollito de Bruselas', 'vegetable', 'Hortaliza de pequeños repollos laterales.'),
    ('Lactuca sativa', 'Lechuga', 'vegetable', 'Hortaliza de hojas tiernas.'),
    ('Spinacia oleracea', 'Espinaca', 'vegetable', 'Hortaliza de hojas verdes.'),
    ('Beta vulgaris var. cicla', 'Acelga', 'vegetable', 'Hortaliza de hojas y pencas comestibles.'),
    ('Eruca vesicaria', 'Rúcula', 'vegetable', 'Hortaliza de hojas de sabor intenso.'),
    ('Petroselinum crispum', 'Perejil', 'aromatic', 'Aromática culinaria de hojas recortadas.'),
    ('Coriandrum sativum', 'Cilantro', 'aromatic', 'Aromática culinaria de hojas y semillas.'),
    ('Ocimum basilicum', 'Albahaca', 'aromatic', 'Aromática sensible al frío.'),
    ('Mentha spicata', 'Menta', 'aromatic', 'Aromática perenne de crecimiento vigoroso.'),
    ('Minthostachys verticillata', 'Menta peperina', 'aromatic', 'Aromática nativa de aroma mentolado.'),
    ('Rosmarinus officinalis', 'Romero', 'aromatic', 'Aromática mediterránea resistente a la sequía.'),
    ('Salvia officinalis', 'Salvia', 'aromatic', 'Aromática perenne de hojas grisáceas.'),
    ('Origanum vulgare', 'Orégano', 'aromatic', 'Aromática culinaria de bajo requerimiento hídrico.'),
    ('Thymus vulgaris', 'Tomillo', 'aromatic', 'Aromática mediterránea de porte bajo.'),
    ('Laurus nobilis', 'Laurel', 'aromatic', 'Árbol o arbusto aromático de hoja persistente.'),
    ('Allium cepa', 'Cebolla', 'vegetable', 'Bulbo de uso culinario.'),
    ('Allium sativum', 'Ajo', 'vegetable', 'Bulbo cultivado en otoño e invierno.'),
    ('Allium schoenoprasum', 'Ciboulette', 'aromatic', 'Aromática de hojas tubulares.'),
    ('Phaseolus vulgaris', 'Poroto', 'vegetable', 'Leguminosa de huerta.'),
    ('Pisum sativum', 'Arveja', 'vegetable', 'Leguminosa de estación fresca.'),
    ('Vicia faba', 'Haba', 'vegetable', 'Leguminosa de estación fresca.'),
    ('Ocimum tenuiflorum', 'Albahaca morada', 'aromatic', 'Aromática de hojas violáceas.'),
    ('Fragaria × ananassa', 'Frutilla', 'fruit', 'Frutal herbáceo apto para maceta y huerta.'),
    ('Morus alba', 'Mora', 'fruit', 'Árbol frutal de crecimiento vigoroso.'),
    ('Malus domestica', 'Manzano', 'fruit', 'Frutal de clima templado.'),
    ('Pyrus communis', 'Peral', 'fruit', 'Frutal de clima templado.'),
    ('Prunus persica', 'Duraznero', 'fruit', 'Frutal de carozo.'),
    ('Prunus armeniaca', 'Damasco', 'fruit', 'Frutal de carozo de clima templado.'),
    ('Prunus domestica', 'Ciruelo', 'fruit', 'Frutal de carozo.'),
    ('Prunus avium', 'Cerezo', 'fruit', 'Frutal de carozo y floración ornamental.'),
    ('Citrus sinensis', 'Naranjo', 'fruit', 'Cítrico de hoja persistente.'),
    ('Citrus limon', 'Limonero', 'fruit', 'Cítrico sensible a las heladas intensas.'),
    ('Citrus reticulata', 'Mandarino', 'fruit', 'Cítrico de fruto aromático.'),
    ('Citrus × paradisi', 'Pomelo', 'fruit', 'Cítrico de fruto grande y jugoso.'),
    ('Olea europaea', 'Olivo', 'fruit', 'Árbol mediterráneo resistente a la sequía.'),
    ('Vitis vinifera', 'Parra', 'fruit', 'Enredadera frutal de hoja caduca.'),
    ('Punica granatum', 'Granado', 'fruit', 'Frutal resistente al calor y a la sequía.'),
    ('Ficus carica', 'Higuera', 'fruit', 'Frutal de hoja caduca y clima templado.'),
    ('Passiflora edulis', 'Maracuyá', 'fruit', 'Enredadera frutal de clima cálido.'),
    ('Acca sellowiana', 'Feijoa', 'fruit', 'Arbusto frutal de clima templado.'),
    ('Psidium guajava', 'Guayabo', 'fruit', 'Frutal de clima cálido.'),
    ('Nerium oleander', 'Laurel de jardín', 'flower', 'Arbusto ornamental de floración abundante.'),
    ('Lavandula angustifolia', 'Lavanda', 'flower', 'Aromática ornamental de clima seco.'),
    ('Rosa × hybrida', 'Rosal', 'flower', 'Arbusto ornamental de floración estacional.'),
    ('Jasminum officinale', 'Jazmín', 'flower', 'Enredadera ornamental perfumada.'),
    ('Hibiscus rosa-sinensis', 'Hibisco', 'flower', 'Arbusto ornamental de flores grandes.'),
    ('Pelargonium × hortorum', 'Malvón', 'flower', 'Ornamental clásica de balcón y patio.'),
    ('Petunia × atkinsiana', 'Petunia', 'flower', 'Ornamental anual de floración prolongada.'),
    ('Tagetes patula', 'Copete', 'flower', 'Ornamental de flor amarilla o naranja.'),
    ('Dianthus caryophyllus', 'Clavel', 'flower', 'Ornamental de flores perfumadas.'),
    ('Chrysanthemum × morifolium', 'Crisantemo', 'flower', 'Ornamental de floración otoñal.'),
    ('Helianthus annuus', 'Girasol', 'flower', 'Planta anual de flor grande y alta luminosidad.'),
    ('Bougainvillea glabra', 'Santa Rita', 'flower', 'Enredadera ornamental de clima templado y cálido.'),
    ('Strelitzia reginae', 'Ave del paraíso', 'flower', 'Ornamental de follaje persistente y flor llamativa.'),
    ('Monstera deliciosa', 'Monstera', 'indoor', 'Planta tropical de interior y luz indirecta.'),
    ('Epipremnum aureum', 'Potus', 'indoor', 'Planta trepadora de interior resistente.'),
    ('Spathiphyllum wallisii', 'Cuna de Moisés', 'indoor', 'Planta de interior de hojas verdes y flores blancas.'),
    ('Dracaena fragrans', 'Palo de agua', 'indoor', 'Planta de interior de crecimiento lento.'),
    ('Sansevieria trifasciata', 'Lengua de suegra', 'indoor', 'Planta resistente de bajo requerimiento hídrico.'),
    ('Ficus elastica', 'Gomero', 'indoor', 'Planta de interior de hojas grandes y brillantes.'),
    ('Ficus benjamina', 'Ficus', 'indoor', 'Árbol ornamental usado como planta de interior.'),
    ('Chlorophytum comosum', 'Lazo de amor', 'indoor', 'Planta colgante resistente para interiores luminosos.'),
    ('Calathea orbifolia', 'Calathea', 'indoor', 'Planta tropical de hojas decorativas.'),
    ('Philodendron hederaceum', 'Filodendro', 'indoor', 'Planta trepadora de interior.'),
    ('Zamioculcas zamiifolia', 'Zamioculca', 'indoor', 'Planta de interior tolerante a la sequía.'),
    ('Crassula ovata', 'Árbol de jade', 'succulent', 'Suculenta de hojas carnosas.'),
    ('Aloe vera', 'Aloe vera', 'succulent', 'Suculenta medicinal de hojas carnosas.'),
    ('Echeveria elegans', 'Echeveria', 'succulent', 'Suculenta en forma de roseta.'),
    ('Schlumbergera truncata', 'Cactus de Navidad', 'succulent', 'Cactus epífito de floración invernal.'),
    ('Opuntia ficus-indica', 'Tuna', 'succulent', 'Cactus de palas y fruto comestible.'),
    ('Cereus repandus', 'Cardón', 'succulent', 'Cactus columnar de clima seco.'),
    ('Mammillaria spinosissima', 'Mammillaria', 'succulent', 'Cactus pequeño de crecimiento lento.'),
    ('Coffea arabica', 'Cafeto', 'indoor', 'Arbusto tropical que requiere luz indirecta.'),
    ('Camellia japonica', 'Camelia', 'flower', 'Arbusto ornamental de clima templado.'),
    ('Gardenia jasminoides', 'Gardenia', 'flower', 'Arbusto ornamental de flores perfumadas.'),
    ('Azalea japonica', 'Azalea', 'flower', 'Arbusto ornamental de floración abundante.')
ON CONFLICT DO NOTHING;

UPDATE garden.species
SET base_watering_interval_hours = COALESCE(
        base_watering_interval_hours,
        CASE category
            WHEN 'vegetable' THEN 48
            WHEN 'aromatic' THEN 36
            WHEN 'fruit' THEN 72
            WHEN 'flower' THEN 72
            WHEN 'indoor' THEN 120
            WHEN 'succulent' THEN 240
            ELSE 48
        END
    ),
    watering_demand = COALESCE(
        watering_demand,
        CASE category
            WHEN 'aromatic' THEN 'medium'
            WHEN 'vegetable' THEN 'medium'
            WHEN 'fruit' THEN 'medium'
            WHEN 'flower' THEN 'medium'
            WHEN 'indoor' THEN 'medium'
            WHEN 'succulent' THEN 'low'
            ELSE 'unknown'
        END
    ),
    watering_criterion = COALESCE(
        NULLIF(btrim(watering_criterion), ''),
        'Comprobar la humedad del sustrato antes de regar.'
    )
WHERE base_watering_interval_hours IS NULL
   OR watering_demand IS NULL
   OR watering_criterion IS NULL
   OR btrim(watering_criterion) = '';
